<?php

namespace App\Modules\Notifications;

use App\Modules\Notifications\Domain\PushDestination;
use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\Crypt;
use Illuminate\Support\Facades\DB;

final readonly class AppointmentPush
{
    public function __construct(private AppointmentReminders $reminders, private PushTransport $transport) {}

    public function configuration(): array
    {
        $public = $this->transport->publicKey();

        return ['enabled' => $public !== null, 'publicKey' => $public];
    }

    public function subscribe(Request $r, array $input): void
    {
        abort_unless($this->transport->publicKey(), 503);
        abort_unless(PushDestination::valid($input), 422);
        $digest = hash('sha256', $input['endpoint']);
        $actor = Actor::id($r);
        DB::transaction(function () use ($actor, $digest, $input) {
            DB::table('accounts')->where('id', $actor)->lockForUpdate()->first();
            $existing = DB::table('appointment_push_subscriptions')->where('endpoint_digest', $digest)->lockForUpdate()->first();
            abort_if($existing && (int) $existing->account_id !== $actor, 409);
            abort_if(! $existing && DB::table('appointment_push_subscriptions')->where('account_id', $actor)->where('destination', '<>', '')->count() >= 10, 409);
            $values = ['account_id' => $actor, 'endpoint_digest' => $digest, 'destination' => Crypt::encryptString(json_encode($input, JSON_THROW_ON_ERROR)), 'updated_at' => now()];
            if ($existing) {
                DB::table('appointment_push_subscriptions')->where('id', $existing->id)->update($values);
            } else {
                // Unique digest arbitrates same-device races across accounts.
                $added = DB::table('appointment_push_subscriptions')->insertOrIgnore($values + ['created_at' => now()]);
                abort_unless($added, 409);
            }
        }, 3);
    }

    public function unsubscribe(Request $r, string $endpoint): void
    {
        // Preserve delivery history. Retire the endpoint without removing the FK target or exposing the subscription to another account.
        $actor = Actor::id($r);
        DB::transaction(function () use ($actor, $endpoint) {
            DB::table('accounts')->where('id', $actor)->lockForUpdate()->first();
            DB::table('appointment_push_subscriptions')->where('account_id', $actor)->where('endpoint_digest', hash('sha256', $endpoint))
                ->update(['endpoint_digest' => hash('sha256', 'revoked:'.bin2hex(random_bytes(32))), 'destination' => '', 'updated_at' => now()]);
        }, 3);
    }

    public function generate(): int
    {
        if (! $this->transport->publicKey()) {
            return 0;
        }
        $count = 0;
        $this->reminders->eligible('push')->whereExists(fn ($q) => $q->selectRaw('1')->from('appointment_push_subscriptions as sub')
            ->whereColumn('sub.account_id', 'bk.customer_id')->where('sub.destination', '<>', '')
            ->whereNotExists(fn ($claim) => $claim->selectRaw('1')->from('appointment_push_deliveries as sent')->whereColumn('sent.subscription_id', 'sub.id')->whereColumn('sent.dispatch_id', 'd.id')))
            ->chunkById(100, function ($rows) use (&$count) {
                foreach ($rows as $dispatch) {
                    $subscriptions = DB::table('appointment_push_subscriptions')->where('account_id', $dispatch->customer_id)->where('destination', '<>', '')->get();
                    foreach ($subscriptions as $sub) {
                        $claim = DB::transaction(function () use ($dispatch, $sub) {
                            DB::table('businesses')->where('id', $dispatch->business_id)->lockForUpdate()->first();
                            DB::table('accounts')->where('id', $dispatch->customer_id)->lockForUpdate()->first();
                            if (! $this->reminders->current((int) $dispatch->id, 'push') || ! DB::table('appointment_push_subscriptions')->where(['id' => $sub->id, 'account_id' => $dispatch->customer_id])->where('destination', '<>', '')->exists()) {
                                return 0;
                            }

                            return DB::table('appointment_push_deliveries')->insertOrIgnore(['dispatch_id' => $dispatch->id, 'subscription_id' => $sub->id, 'state' => 'sending', 'created_at' => now(), 'updated_at' => now()]);
                        }, 3);
                        if (! $claim) {
                            continue;
                        }
                        $saved = DB::table('appointment_push_subscriptions')->where('id', $sub->id)->where('account_id', $dispatch->customer_id)->where('destination', '<>', '')->first();
                        $state = 'cancelled';
                        if ($saved && $this->reminders->current((int) $dispatch->id, 'push')) {
                            try {
                                $destination = json_decode(Crypt::decryptString($saved->destination), true, flags: JSON_THROW_ON_ERROR);
                                $state = $this->transport->send($destination);
                            } catch (\Throwable) {
                                $state = 'unknown';
                            }
                            if ($state === 'expired') {
                                DB::table('appointment_push_subscriptions')->where('id', $saved->id)->where('destination', $saved->destination)->update(['endpoint_digest' => hash('sha256', 'expired:'.bin2hex(random_bytes(32))), 'destination' => '', 'updated_at' => now()]);
                            }
                        }
                        DB::table('appointment_push_deliveries')->where('dispatch_id', $dispatch->id)->where('subscription_id', $sub->id)->where('state', 'sending')->update(['state' => $state, 'updated_at' => now()]);
                        $count++;
                    }
                }
            }, 'd.id', 'id');

        return $count;
    }
}
