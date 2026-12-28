<?php

namespace App\Modules\Commercial;

use App\Modules\Notifications\AppointmentReminders;
use Carbon\CarbonImmutable;
use Illuminate\Support\Facades\DB;

final readonly class AppointmentSmsOutbox
{
    public function __construct(private AppointmentReminders $reminders, private ReminderTransport $transport, private ReminderSmsOutbox $ledger) {}

    private function claim(int $id): ?object
    {
        return DB::transaction(function () use ($id) {
            $candidate = $this->reminders->current($id, 'sms');
            if (! $candidate) {
                return null;
            }
            DB::table('businesses')->where('id', $candidate->business_id)->lockForUpdate()->first();
            DB::table('accounts')->where('id', $candidate->customer_id)->lockForUpdate()->first();
            $row = $this->reminders->current($id, 'sms');
            if (! $row || CarbonImmutable::parse($row->created_at, 'UTC')->lt(CarbonImmutable::parse(config('pertime.sms_cutover_utc')))
                || ! preg_match('/^09[0-9]{9}$/D', (string) $row->mobile) || DB::table('sms_deliveries')->where('appointment_dispatch_id', $id)->exists()) {
                return null;
            }
            $tariff = DB::table('sms_tariff_revisions')->orderByDesc('id')->first();
            $charge = (int) ($tariff->amount_rial ?? 0);
            $funded = (int) DB::table('wallet_entries as w')->join('payment_intents as p', 'p.id', '=', 'w.payment_id')->where('w.business_id', $row->business_id)->where('p.state', 'settled')->where('p.gateway', '<>', 'pertime-sandbox')->sum('w.amount_rial');
            $charges = ReminderSmsOutbox::charges((int) $row->business_id);
            if ($charge < 1 || $funded - $charges['settled'] - $charges['held'] < $charge) {
                return null;
            }
            $row->localId = random_int(1000000000, 9007199254740991);
            $row->deliveryId = DB::table('sms_deliveries')->insertGetId(['appointment_dispatch_id' => $id, 'business_id' => $row->business_id, 'tariff_id' => $tariff->id,
                'local_id' => $row->localId, 'charge_rial' => $charge, 'state' => 'sending', 'created_at' => now(), 'updated_at' => now()]);

            return $row;
        }, 3);
    }

    public function dispatch(): int
    {
        if (! $this->transport->enabled()) {
            return 0;
        }
        $count = 0;
        $this->reminders->eligible('sms')->where('d.created_at', '>=', CarbonImmutable::parse(config('pertime.sms_cutover_utc')))
            ->whereNotExists(fn ($q) => $q->selectRaw('1')->from('sms_deliveries as sd')->whereColumn('sd.appointment_dispatch_id', 'd.id'))
            ->chunkById(100, function ($rows) use (&$count) {
                foreach ($rows as $candidate) {
                    $claim = $this->claim((int) $candidate->id);
                    if (! $claim) {
                        continue;
                    }
                    // If consent, preferences or booking changed between claim and send, release the claim without external I/O.
                    if (! $this->reminders->current((int) $candidate->id, 'sms')) {
                        DB::table('sms_deliveries')->where('id', $claim->deliveryId)->where('state', 'sending')->update(['state' => 'cancelled', 'updated_at' => now()]);

                        continue;
                    }
                    $providerId = $this->transport->send($claim->mobile, 'پرتایم: زمان نوبت شما در ساعت '.$claim->start_time.' نزدیک است.', $claim->localId);
                    if ($providerId) {
                        $this->ledger->accept($claim->deliveryId, $providerId);
                    } else {
                        DB::table('sms_deliveries')->where('id', $claim->deliveryId)->where('state', 'sending')->update(['state' => 'unknown', 'updated_at' => now()]);
                    }
                    $count++;
                }
            }, 'd.id', 'id');

        return $count;
    }
}
