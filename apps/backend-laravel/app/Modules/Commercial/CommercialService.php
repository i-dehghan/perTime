<?php

namespace App\Modules\Commercial;

use App\Support\Actor;
use App\Support\LocalRequest;
use App\Support\Pagination;
use Carbon\CarbonImmutable;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Str;
use Illuminate\Validation\ValidationException;

final class CommercialService
{
    /** No external gateway exists in this port. Only the owner-approved isolated local simulation. */
    public function sandbox(Request $r): bool
    {
        return LocalRequest::allowsPaymentSandbox($r);
    }

    public static function rial(mixed $value): int
    {
        if (! (is_int($value) || is_string($value)) || ! preg_match('/\A[0-9]{1,15}\z/', (string) $value) || (int) $value < 1) {
            throw ValidationException::withMessages(['amountRial' => 'Enter a positive integer Rial amount (maximum 999,999,999,999,999).']);
        }

        return (int) $value;
    }

    private function business(Request $r, int $id, bool $lock = false): object
    {
        if (Actor::role($r) === 'provider') {
            return Actor::business($r, $id, $lock);
        }
        abort_unless(Actor::role($r) === 'admin', 403);
        $q = DB::table('businesses')->where('id', $id);
        if ($lock) {
            $q->lockForUpdate();
        }

        return $q->first() ?? abort(404);
    }

    public function plans(Request $r): array
    {
        return DB::table('subscription_plans')->when(Actor::role($r) === 'provider', fn ($q) => $q->where('is_active', true))->orderBy('id')->get()->map(static fn ($p) => [
            'id' => (string) $p->id, 'name' => $p->name, 'durationDays' => (int) $p->duration_days, 'priceRial' => (int) $p->price_rial, 'isActive' => (bool) $p->is_active])->all();
    }

    public function savePlan(array $d, ?int $id): string
    {
        return DB::transaction(function () use ($d, $id) {
            $v = ['name' => trim($d['name']), 'duration_days' => $d['durationDays'], 'price_rial' => self::rial($d['priceRial']), 'is_active' => $d['isActive'], 'updated_at' => now()];
            if ($id !== null) {
                abort_unless(DB::table('subscription_plans')->where('id', $id)->lockForUpdate()->exists(), 404);
            }
            abort_if(DB::table('subscription_plans')->where('name', $v['name'])->when($id, fn ($q) => $q->where('id', '<>', $id))->exists(), 409);
            if ($id === null) {
                return (string) DB::table('subscription_plans')->insertGetId($v + ['created_at' => now()]);
            }
            DB::table('subscription_plans')->where('id', $id)->update($v);

            return (string) $id;
        }, 3);
    }

    public function history(Request $r, int $id): array
    {
        $this->business($r, $id);
        $q = DB::table('business_subscriptions as s')->join('payment_intents as p', 'p.id', '=', 's.payment_id')->where('s.business_id', $id)->where('p.state', 'settled');
        if (! $this->sandbox($r)) {
            $q->where('p.gateway', '<>', 'pertime-sandbox');
        }

        return Pagination::apply($q->select('s.*', 'p.gateway')->orderByDesc('s.id'), $r)->get()->map(static function ($s) {
            $now = CarbonImmutable::now();

            return ['id' => (string) $s->id, 'planId' => (string) $s->plan_id, 'planName' => $s->plan_name, 'durationDays' => (int) $s->duration_days, 'priceRial' => (int) $s->price_rial,
                'startsUtc' => $s->starts_at, 'endsUtc' => $s->ends_at, 'state' => CarbonImmutable::parse($s->ends_at)->lte($now) ? 'expired' : (CarbonImmutable::parse($s->starts_at)->gt($now) ? 'scheduled' : 'active'), 'source' => $s->gateway];
        })->all();
    }

    private function balance(Request $r, int $id): int
    {
        $q = DB::table('wallet_entries as w')->join('payment_intents as p', 'p.id', '=', 'w.payment_id')->where('w.business_id', $id)->where('p.state', 'settled');
        if (! $this->sandbox($r)) {
            $q->where('p.gateway', '<>', 'pertime-sandbox');
        }

        return (int) $q->sum('w.amount_rial') - ReminderSmsOutbox::charges($id)['settled'];
    }

    public function wallet(Request $r, int $id): array
    {
        $this->business($r, $id);
        $q = DB::table('wallet_entries as w')->join('payment_intents as p', 'p.id', '=', 'w.payment_id')->where('w.business_id', $id)->where('p.state', 'settled');
        if (! $this->sandbox($r)) {
            $q->where('p.gateway', '<>', 'pertime-sandbox');
        }
        $entries = Pagination::apply($q->select('w.*', 'p.gateway')->orderByDesc('w.id'), $r)->get()->map(static fn ($w) => ['id' => (string) $w->id, 'sequence' => (int) $w->id, 'kind' => $w->kind, 'amountRial' => (string) $w->amount_rial, 'balanceAfterRial' => (string) $w->balance_after_rial, 'createdUtc' => $w->created_at, 'gateway' => $w->gateway]);
        $balance = $this->balance($r, $id);
        $charges = ReminderSmsOutbox::charges($id);
        $deliveries = Pagination::apply(DB::table('sms_deliveries')->where('business_id', $id)->orderByDesc('id'), $r)->get()->map(fn ($d) => ['id' => (string) $d->id, 'state' => $d->state, 'chargeRial' => (string) $d->charge_rial, 'createdUtc' => $d->created_at, 'completedUtc' => $d->settled_at, 'providerMessageId' => $d->provider_message_id === null ? null : (string) $d->provider_message_id]);

        return ['balanceRial' => (string) $balance, 'availableRial' => (string) ($balance - $charges['held']), 'reservedRial' => (string) $charges['held'], 'entries' => $entries, 'deliveries' => $deliveries, 'smsTransportEnabled' => app(ReminderTransport::class)->enabled()];
    }

    public function payments(Request $r, int $id): array
    {
        $this->business($r, $id);
        $q = DB::table('payment_intents')->where('business_id', $id);
        if (! $this->sandbox($r)) {
            $q->where('gateway', '<>', 'pertime-sandbox');
        }

        return Pagination::apply($q->orderByDesc('id'), $r)->get()->map(static fn ($p) => ['id' => (string) $p->id, 'purpose' => $p->purpose, 'gateway' => $p->gateway, 'amountRial' => (string) $p->amount_rial, 'state' => $p->state, 'createdUtc' => $p->created_at, 'settledUtc' => $p->settled_at])->all();
    }

    public function initiate(Request $r, int $id, array $d): string
    {
        abort_unless($this->sandbox($r) && Actor::role($r) === 'provider', 503, 'Live payment gateway is not configured.');

        return DB::transaction(function () use ($r, $id, $d) {
            $this->business($r, $id, true);
            $plan = null;
            $old = DB::table('payment_intents')->where(['business_id' => $id, 'request_id' => $d['requestId']])->first();
            if ($old) {
                abort_unless((int) $old->actor_id === Actor::id($r) && $old->purpose === $d['purpose'] &&
                    ($d['purpose'] === 'subscription' ? (int) $old->plan_id === (int) ($d['planId'] ?? 0) : (int) $old->amount_rial === self::rial($d['amountRial'] ?? null)), 409);

                return (string) $old->id;
            }
            if ($d['purpose'] === 'subscription') {
                $plan = DB::table('subscription_plans')->where(['id' => $d['planId'] ?? 0, 'is_active' => true])->first() ?? abort(404);
                $amount = (int) $plan->price_rial;
            } else {
                $amount = self::rial($d['amountRial'] ?? null);
            }

            return (string) DB::table('payment_intents')->insertGetId(['business_id' => $id, 'actor_id' => Actor::id($r), 'request_id' => $d['requestId'],
                'purpose' => $d['purpose'], 'gateway' => 'pertime-sandbox', 'amount_rial' => $amount, 'plan_id' => $plan->id ?? null, 'plan_name' => $plan->name ?? null,
                'plan_duration_days' => $plan->duration_days ?? null, 'state' => 'bound', 'gateway_state' => 'pending', 'created_at' => now(), 'updated_at' => now()]);
        }, 3);
    }

    private function checkoutRow(Request $r, int $id, bool $lock = false): object
    {
        abort_unless($this->sandbox($r) && Actor::role($r) === 'provider', 404);
        $q = DB::table('payment_intents')->where(['id' => $id, 'actor_id' => Actor::id($r), 'gateway' => 'pertime-sandbox']);
        if ($lock) {
            $q->lockForUpdate();
        }$p = $q->first() ?? abort(404);
        $this->business($r, (int) $p->business_id);

        return $p;
    }

    public function checkout(Request $r, int $id): array
    {
        $p = $this->checkoutRow($r, $id);

        return ['intentId' => (string) $p->id, 'businessId' => (string) $p->business_id, 'businessName' => DB::table('businesses')->where('id', $p->business_id)->value('name'),
            'purpose' => $p->purpose, 'amountRial' => (string) $p->amount_rial, 'planName' => $p->plan_name, 'state' => $p->state, 'gatewayState' => $p->gateway_state,
            'reference' => $p->reference];
    }

    public function decide(Request $r, int $id, string $decision): array
    {
        DB::transaction(function () use ($r, $id, $decision) {
            $initial = $this->checkoutRow($r, $id);
            $this->business($r, (int) $initial->business_id, true);
            $p = $this->checkoutRow($r, $id, true);
            if (in_array($p->state, ['settled', 'failed'], true)) {
                abort_if($p->gateway_state !== $decision, 409);

                return;
            }
            if ($decision === 'failed') {
                DB::table('payment_intents')->where('id', $id)->update(['state' => 'failed', 'gateway_state' => 'failed', 'updated_at' => now()]);

                return;
            }
            // Simulated merchant confirms the server-stored intent amount, not client-supplied amounts.
            abort_unless($decision === 'paid' && $p->gateway === 'pertime-sandbox', 409);
            if ($p->purpose === 'wallet') {
                $balance = $this->balance($r, (int) $p->business_id);
                $amount = (int) $p->amount_rial;
                abort_if($balance > PHP_INT_MAX - $amount, 409, 'Wallet limit exceeded.');
                DB::table('wallet_entries')->insert(['business_id' => $p->business_id, 'payment_id' => $p->id, 'kind' => 'credit', 'amount_rial' => $amount, 'balance_after_rial' => $balance + $amount, 'created_at' => now(), 'updated_at' => now()]);
            } else {
                $latest = DB::table('business_subscriptions')->where('business_id', $p->business_id)->max('ends_at');
                $start = CarbonImmutable::now();
                if ($latest && CarbonImmutable::parse($latest)->gt($start)) {
                    $start = CarbonImmutable::parse($latest);
                }
                DB::table('business_subscriptions')->insert(['business_id' => $p->business_id, 'payment_id' => $p->id, 'plan_id' => $p->plan_id, 'plan_name' => $p->plan_name, 'duration_days' => $p->plan_duration_days, 'price_rial' => $p->amount_rial, 'starts_at' => $start, 'ends_at' => $start->addDays((int) $p->plan_duration_days), 'created_at' => now(), 'updated_at' => now()]);
            }
            DB::table('payment_intents')->where('id', $id)->update(['state' => 'settled', 'gateway_state' => 'paid', 'reference' => 'test-'.Str::uuid(), 'settled_at' => now(), 'updated_at' => now()]);
        }, 3);

        return $this->checkout($r, $id);
    }

    public function tariff(): array
    {
        $t = DB::table('sms_tariff_revisions')->orderByDesc('id')->first();

        return ['tariff' => $t ? ['amountRial' => (string) $t->amount_rial, 'createdUtc' => $t->created_at] : null];
    }

    public function saveTariff(Request $r, mixed $amount): array
    {
        DB::table('sms_tariff_revisions')->insert(['amount_rial' => self::rial($amount), 'actor_id' => Actor::id($r), 'created_at' => now(), 'updated_at' => now()]);

        return $this->tariff();
    }

    public function financialReport(Request $r): array
    {
        $input = $r->validate(['days' => 'sometimes|integer|in:7,30,90', 'page' => 'sometimes|integer|min:1|max:10000', 'size' => 'sometimes|integer|min:1|max:100']);
        $days = (int) ($input['days'] ?? 30);
        $today = CarbonImmutable::now('Asia/Tehran')->startOfDay();
        $from = $today->subDays($days - 1);
        $q = DB::table('payment_intents')->where('state', 'settled');
        if (! $this->sandbox($r)) {
            $q->where('gateway', '<>', 'pertime-sandbox');
        }
        $funding = (clone $q)->where('settled_at', '>=', $from->utc())->where('settled_at', '<', $today->addDay()->utc())->selectRaw('gateway,purpose,count(*) as count,sum(amount_rial) as amount')->groupBy('gateway', 'purpose')->get()
            ->map(static fn ($g) => ['gateway' => $g->gateway, 'purpose' => $g->purpose, 'count' => (int) $g->count, 'amountRial' => (string) $g->amount])->all();
        $charges = ReminderSmsOutbox::charges();
        $balance = (int) (clone $q)->where('purpose', 'wallet')->sum('amount_rial') - $charges['settled'];
        $sms = DB::table('sms_deliveries')->where('created_at', '>=', $from->utc())->where('created_at', '<', $today->addDay()->utc());
        $states = (clone $sms)->selectRaw('state,count(*) as count,sum(charge_rial) as amount')->groupBy('state')->get();
        $rows = Pagination::apply((clone $sms)->orderByDesc('id'), $r, 25)->get()->map(fn ($d) => ['id' => (string) $d->id, 'businessId' => (string) $d->business_id, 'state' => $d->state, 'chargeRial' => (string) $d->charge_rial, 'createdUtc' => $d->created_at, 'completedUtc' => $d->settled_at]);

        return ['from' => $from->toDateString(), 'through' => $today->toDateString(), 'asOfUtc' => now()->toIso8601String(),
            'walletBalanceRial' => (string) $balance, 'reservedRial' => (string) $charges['held'], 'availableRial' => (string) ($balance - $charges['held']), 'smsSettledRial' => (string) $charges['settled'], 'currentTariffRial' => $this->tariff()['tariff']['amountRial'] ?? null,
            'verifiedFunding' => $funding, 'smsStates' => $states, 'smsAttemptCount' => (clone $sms)->count(), 'smsRows' => $rows, 'page' => $input['page'] ?? 1, 'size' => $input['size'] ?? 25, 'smsTransportEnabled' => app(ReminderTransport::class)->enabled()];
    }
}
