<?php

namespace App\Modules\Commercial;

use App\Modules\Visits\Domain\ServiceRecurrence;
use Carbon\CarbonImmutable;
use Illuminate\Support\Facades\DB;

final class ReminderSmsOutbox
{
    public function __construct(private readonly ReminderTransport $transport) {}

    public static function charges(?int $businessId = null): array
    {
        $q = DB::table('sms_deliveries')->when($businessId !== null, fn ($q) => $q->where('business_id', $businessId));

        return ['settled' => (int) (clone $q)->where('state', 'accepted')->sum('charge_rial'),
            'held' => (int) (clone $q)->whereIn('state', ['sending', 'unknown'])->sum('charge_rial')];
    }

    private function eligible()
    {
        return DB::table('reminder_dispatches as rd')->join('visits as v', 'v.id', '=', 'rd.visit_id')
            ->join('services as s', 's.id', '=', 'v.service_id')->join('businesses as b', 'b.id', '=', 'v.business_id')
            ->join('accounts as a', 'a.id', '=', 'v.customer_id')
            ->join('relationships as rel', fn ($j) => $j->on('rel.business_id', '=', 'v.business_id')->on('rel.customer_id', '=', 'v.customer_id'))
            ->join('reminder_preferences as p', fn ($j) => $j->on('p.business_id', '=', 'v.business_id')->on('p.customer_id', '=', 'v.customer_id'))
            ->where('rd.channel', 'internal')->where('rd.created_at', '>=', CarbonImmutable::parse(config('pertime.sms_cutover_utc')))
            ->where('b.active', true)->where('s.active', true)->whereColumn('s.category_id', 'b.category_id')->whereExists(fn ($q) => $q->selectRaw('1')->from('categories as c')->whereColumn('c.id', 's.category_id')->where('c.active', true))->where('a.active', true)->where('rel.state', 'granted')->where('rel.is_muted', false)
            ->where('p.enabled', true)->where('p.sms_enabled', true)
            ->whereNotExists(fn ($q) => $q->selectRaw('1')->from('visits as newer')->whereColumn('newer.business_id', 'v.business_id')->whereColumn('newer.customer_id', 'v.customer_id')->whereColumn('newer.service_id', 'v.service_id')
                ->where(fn ($w) => $w->whereColumn('newer.visited_on', '>', 'v.visited_on')->orWhere(fn ($x) => $x->whereColumn('newer.visited_on', 'v.visited_on')->whereRaw('(COALESCE(newer.visited_at_utc, newer.created_at) > COALESCE(v.visited_at_utc, v.created_at) OR (COALESCE(newer.visited_at_utc, newer.created_at) = COALESCE(v.visited_at_utc, v.created_at) AND newer.id > v.id))'))))
            ->select('rd.id', 'rd.effective_due', 'v.business_id', 'v.customer_id', 'v.customer_override', 'v.provider_due', 'v.provider_due_at_utc', 'p.weekdays', 'a.mobile', 's.name as service', 'b.name as business');
    }

    private function claim(int $reminderId): ?object
    {
        return DB::transaction(function () use ($reminderId) {
            $initial = $this->eligible()->where('rd.id', $reminderId)->first();
            if (! $initial) {
                return null;
            }
            DB::table('businesses')->where('id', $initial->business_id)->lockForUpdate()->first();
            $row = $this->eligible()->where('rd.id', $reminderId)->first();
            if (! $row || ! preg_match('/^09[0-9]{9}$/D', (string) $row->mobile) || DB::table('sms_deliveries')->where('reminder_id', $reminderId)->exists()) {
                return null;
            }
            $due = ServiceRecurrence::effectiveDate($row);
            if ($due->format('Y-m-d') !== $row->effective_due) {
                return null;
            }
            $tariff = DB::table('sms_tariff_revisions')->orderByDesc('id')->first();
            if (! $tariff) {
                return null;
            }
            // Only verified real gateway credits may finance external SMS. Sandbox funding is never eligible.
            $funded = (int) DB::table('wallet_entries as w')->join('payment_intents as p', 'p.id', '=', 'w.payment_id')->where('w.business_id', $row->business_id)->where('p.state', 'settled')->where('p.gateway', '<>', 'pertime-sandbox')->sum('w.amount_rial');
            $charge = (int) $tariff->amount_rial;
            $charges = self::charges((int) $row->business_id);
            if ($charge < 1 || $funded - $charges['settled'] - $charges['held'] < $charge) {
                return null;
            }
            $row->localId = random_int(1000000000, 9007199254740991);
            $row->deliveryId = DB::table('sms_deliveries')->insertGetId(['reminder_id' => $reminderId, 'business_id' => $row->business_id, 'tariff_id' => $tariff->id,
                'local_id' => $row->localId, 'charge_rial' => $charge, 'state' => 'sending', 'created_at' => now(), 'updated_at' => now()]);

            return $row;
        }, 3);
    }

    public function accept(int $id, int $providerId): void
    {
        DB::transaction(function () use ($id, $providerId) {
            $original = DB::table('sms_deliveries')->where('id', $id)->first();
            if (! $original) {
                return;
            }
            DB::table('businesses')->where('id', $original->business_id)->lockForUpdate()->first();
            $row = DB::table('sms_deliveries')->where('id', $id)->lockForUpdate()->first();
            if (! in_array($row->state, ['sending', 'unknown'], true)) {
                return;
            }
            if (DB::table('sms_deliveries')->where('provider_message_id', $providerId)->where('id', '<>', $id)->exists()) {
                return;
            }
            DB::table('sms_deliveries')->where('id', $id)->update(['state' => 'accepted', 'provider_message_id' => $providerId, 'settled_at' => now(), 'updated_at' => now()]);
        }, 3);
    }

    public function dispatch(): int
    {
        if (! $this->transport->enabled()) {
            return 0;
        }
        $count = 0;
        $this->eligible()->whereNotExists(fn ($q) => $q->selectRaw('1')->from('sms_deliveries as d')->whereColumn('d.reminder_id', 'rd.id'))
            ->chunkById(100, function ($rows) use (&$count) {
                foreach ($rows as $item) {
                    $claim = $this->claim((int) $item->id);
                    if (! $claim) {
                        continue;
                    }
                    // Recheck consent immediately before I/O. If unknown due to a crash, never automatically resend.
                    if (! $this->eligible()->where('rd.id', $item->id)->exists()) {
                        DB::table('sms_deliveries')->where('id', $claim->deliveryId)->where('state', 'sending')->update(['state' => 'cancelled', 'updated_at' => now()]);

                        continue;
                    }
                    $providerId = $this->transport->send($claim->mobile, "پرتایم: موعد {$claim->service} در {$claim->business} فرا رسیده است.", $claim->localId);
                    if ($providerId) {
                        $this->accept($claim->deliveryId, $providerId);
                    } else {
                        DB::table('sms_deliveries')->where('id', $claim->deliveryId)->where('state', 'sending')->update(['state' => 'unknown', 'updated_at' => now()]);
                    }
                    $count++;
                }
            }, 'rd.id', 'id');

        return $count;
    }

    public function reconcile(): int
    {
        if (! $this->transport->enabled()) {
            return 0;
        }
        $count = 0;
        $rows = DB::table('sms_deliveries')->whereIn('state', ['unknown', 'sending'])->where('created_at', '>=', now()->subHours(12))
            ->where('created_at', '>=', CarbonImmutable::parse(config('pertime.sms_cutover_utc')))->where('created_at', '<=', now()->subMinutes(2))
            ->where(fn ($q) => $q->whereNull('last_status_at')->orWhere('last_status_at', '<=', now()->subMinutes(2)))->orderBy('id')->limit(100)->get();
        foreach ($rows as $row) {
            $claimed = DB::table('sms_deliveries')->where('id', $row->id)->whereIn('state', ['sending', 'unknown'])
                ->where(fn ($q) => $q->whereNull('last_status_at')->orWhere('last_status_at', '<=', now()->subMinutes(2)))
                ->update(['last_status_at' => now(), 'updated_at' => now()]);
            if (! $claimed) {
                continue;
            }
            $status = $this->transport->lookup((int) $row->local_id);
            if (! $status) {
                continue;
            }
            DB::table('sms_deliveries')->where('id', $row->id)->whereIn('state', ['sending', 'unknown'])->update(['last_status_code' => $status['status'], 'updated_at' => now()]);
            // Only exact positive provider status releases the hold as a debit. Failure/unknown stays held.
            if (in_array($status['status'], [4, 5, 10], true) && $status['providerId']) {
                $this->accept((int) $row->id, $status['providerId']);
            }
            $count++;
        }

        return $count;
    }
}
