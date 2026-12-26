<?php

namespace App\Modules\Membership;

use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class MembershipService
{
    private const PREFIX = ['invite' => 'pertime:invite:v1:', 'check-in' => 'pertime:v1:'];

    private function event(int $relationship, int $actor, string $state): void
    {
        DB::table('consent_events')->insert(['relationship_id' => $relationship, 'actor_id' => $actor, 'state' => $state, 'created_at' => now()]);
    }

    private function pending(int $businessId, string $mobile, int $actor): int
    {
        $current = DB::table('relationships')->where('business_id', $businessId)->where('mobile', $mobile)->lockForUpdate()->first();
        if ($current) {
            abort_unless($current->state === 'pending', 409);

            return $current->id;
        }
        $id = DB::table('relationships')->insertGetId(['business_id' => $businessId, 'mobile' => $mobile, 'state' => 'pending', 'requested_at' => now(), 'created_at' => now(), 'updated_at' => now()]);
        $this->event($id, $actor, 'pending');
        $customer = DB::table('accounts as a')->join('account_roles as ar', 'ar.account_id', '=', 'a.id')->where('a.mobile', $mobile)->where('ar.role', 'customer')->where('a.active', true)->first(['a.id']);
        if ($customer) {
            Actor::notify($customer->id, 'customer', 'relationship_pending', 'درخواست عضویت', 'یک کسب‌وکار برای شما درخواست عضویت ثبت کرده است.');
        }

        return $id;
    }

    public function request(Request $r, int $businessId, string $mobile): array
    {
        return DB::transaction(function () use ($r, $businessId, $mobile) {
            Actor::business($r, $businessId, true);

            return ['id' => (string) $this->pending($businessId, $mobile, Actor::id($r))];
        }, 3);
    }

    public function decide(Request $r, int $id, string $state): array
    {
        return DB::transaction(function () use ($r, $id, $state) {
            $account = $r->attributes->get('identity');
            $candidate = DB::table('relationships')->where('id', $id)->where('mobile', $account->mobile)->first() ?? abort(404);
            // Lock in consistent business->relationship order, shared with token/booking paths.
            $business = DB::table('businesses')->where('id', $candidate->business_id)->where('active', true)->lockForUpdate()->first() ?? abort(404);
            $row = DB::table('relationships')->where('id', $id)->where('mobile', $account->mobile)->where(fn ($q) => $q->whereNull('customer_id')->orWhere('customer_id', Actor::id($r)))->lockForUpdate()->first() ?? abort(404);
            if ($row->state === $state) {
                return ['id' => (string) $row->id];
            }
            abort_unless($state === 'revoked' ? $row->state === 'granted' : $row->state === 'pending', 409);
            $changes = ['state' => $state, 'updated_at' => now()];
            if ($state === 'granted') {
                $changes += ['customer_id' => Actor::id($r), 'consented_at' => now()];
            }
            DB::table('relationships')->where('id', $id)->update($changes);
            if ($state === 'revoked') {
                DB::table('qr_codes')->where('business_id', $row->business_id)->where('customer_id', Actor::id($r))->whereNull('consumed_at')->update(['consumed_at' => now()]);
            }
            $this->event($id, Actor::id($r), $state);
            $label = match ($state) {
                'granted' => 'پذیرفته شد','rejected' => 'رد شد','revoked' => 'لغو شد'
            };
            Actor::notify($business->owner_id, 'provider', 'relationship_'.$state, 'درخواست عضویت', 'درخواست عضویت مشتری ••••'.substr($account->mobile, -4).' در '.$business->name.' '.$label.'.');
            Actor::notify(Actor::id($r), 'customer', 'relationship_customer_'.$state, 'وضعیت عضویت', 'درخواست عضویت شما در '.$business->name.' '.$label.'.');

            return ['id' => (string) $id];
        }, 3);
    }

    public function issue(Request $r, int $bid, string $purpose): array
    {
        return DB::transaction(function () use ($r, $bid, $purpose) {
            Actor::business($r, $bid, true);
            $customer = $purpose === 'check-in' ? Actor::id($r) : null;
            $code = self::PREFIX[$purpose].rtrim(strtr(base64_encode(random_bytes(32)), '+/', '-_'), '=');
            $expires = now()->addMinutes(2);
            DB::table('qr_codes')->where('business_id', $bid)->where('purpose', $purpose)->where('customer_id', $customer)->whereNull('consumed_at')->update(['consumed_at' => now()]);
            DB::table('qr_codes')->insert(['business_id' => $bid, 'customer_id' => $customer, 'purpose' => $purpose, 'digest' => hash('sha256', $code), 'expires_at' => $expires, 'created_at' => now(), 'updated_at' => now()]);

            return ['code' => $code, 'expiresUtc' => $expires->toISOString()];
        }, 3);
    }

    private function candidate(string $code, string $purpose): object
    {
        abort_unless(preg_match('/^'.preg_quote(self::PREFIX[$purpose], '/').'[A-Za-z0-9_-]{43}$/D', $code), 404);

        return DB::table('qr_codes')->where('purpose', $purpose)->where('digest', hash('sha256', $code))->whereNull('consumed_at')->where('expires_at', '>', now())->first() ?? abort(404);
    }

    private function consume(object $candidate): void
    {
        abort_unless(DB::table('qr_codes')->where('id', $candidate->id)->whereNull('consumed_at')->where('expires_at', '>', now())->update(['consumed_at' => now(), 'updated_at' => now()]) === 1, 404);
    }

    public function redeemInvite(Request $r, string $code): array
    {
        return DB::transaction(function () use ($r, $code) {
            $candidate = $this->candidate($code, 'invite');
            abort_unless(DB::table('businesses')->where('id', $candidate->business_id)->where('active', true)->lockForUpdate()->first(), 404);
            $account = $r->attributes->get('identity');
            $id = $this->pending($candidate->business_id, $account->mobile, Actor::id($r));
            $this->consume($candidate);

            return ['id' => (string) $id];
        }, 3);
    }

    public function redeemCheckIn(Request $r, int $bid, string $code): array
    {
        return DB::transaction(function () use ($r, $bid, $code) {
            Actor::business($r, $bid, true);
            $candidate = $this->candidate($code, 'check-in');
            abort_unless((int) $candidate->business_id === $bid, 404);
            $rel = DB::table('relationships as rel')->join('accounts as a', 'a.id', '=', 'rel.customer_id')->where('rel.business_id', $bid)->where('rel.customer_id', $candidate->customer_id)->where('rel.state', 'granted')->where('a.active', true)->select('rel.id', 'a.display_name')->first() ?? abort(404);
            $this->consume($candidate);

            return ['id' => (string) $candidate->id, 'customerRelationshipId' => (string) $rel->id, 'displayName' => $rel->display_name, 'redeemedUtc' => now()->toISOString()];
        }, 3);
    }
}
