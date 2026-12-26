<?php

namespace App\Modules\Identity;

use App\Support\LocalRequest;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Hash;
use Illuminate\Support\Str;

final class IdentityService
{
    public function __construct(private KavenegarOtpDelivery $delivery) {}

    private function digest(string $id, string $mobile, string $role, string $code, bool $fixture): string
    {
        $purpose = $fixture ? 'fixture' : 'sms';

        return hash_hmac('sha256', "$purpose|$id|$mobile|$role|$code", (string) (config('pertime.otp_key') ?: config('app.key')));
    }

    public function issue(Request $request, string $mobile, string $role): array
    {
        $local = LocalRequest::allowsOtpFixture($request);
        abort_unless($local || $this->delivery->enabled(), 503, 'OTP delivery is not configured.');
        abort_unless(config('app.key'), 503);
        $resend = $local && config('pertime.local_otp_resend_seconds') !== null ? max(0, min(60, (int) config('pertime.local_otp_resend_seconds'))) : (int) config('pertime.otp_resend_seconds');
        $id = (string) Str::uuid();
        $code = str_pad((string) random_int(0, 9999), 4, '0', STR_PAD_LEFT);
        DB::transaction(function () use ($id, $code, $mobile, $role, $resend, $local) {
            // Insert a placeholder to acquire an existing row lock even on first-use races.
            DB::table('otp_challenges')->insertOrIgnore(['id' => $id, 'mobile' => $mobile, 'role' => $role, 'digest' => $this->digest($id, $mobile, $role, $code, $local), 'expires_at' => now(), 'created_at' => now()->subDay(), 'updated_at' => now()]);
            $current = DB::table('otp_challenges')->where('mobile', $mobile)->where('role', $role)->lockForUpdate()->first();
            abort_if(now()->diffInSeconds(Carbon::parse($current->created_at), true) < $resend, 429);
            DB::table('otp_challenges')->where('mobile', $mobile)->where('role', $role)->update(['id' => $id, 'digest' => $this->digest($id, $mobile, $role, $code, $local), 'attempts' => 0, 'expires_at' => now()->addSeconds(config('pertime.otp_expires_seconds')), 'consumed_at' => null, 'created_at' => now(), 'updated_at' => now()]);
        }, 3);
        if (! $local && ! $this->delivery->send($mobile, $code)) {
            // Do not retry unknown acknowledgement or expose provider/secret details.
            DB::table('otp_challenges')->where('id', $id)->update(['consumed_at' => now(), 'updated_at' => now()]);
            abort(503, 'OTP delivery unavailable.');
        }
        $out = ['challengeId' => $id, 'resendSeconds' => $resend, 'expiresSeconds' => config('pertime.otp_expires_seconds')];
        if ($local) {
            $out['testCode'] = $code;
        }

        return $out;
    }

    public function verify(Request $request, array $input, bool $registration): ?object
    {
        $local = LocalRequest::allowsOtpFixture($request);
        abort_unless($local || $this->delivery->enabled(), 503, 'OTP delivery is not configured.');

        return DB::transaction(function () use ($input, $registration, $local) {
            $challenge = DB::table('otp_challenges')->where('id', $input['challengeId'])->where('mobile', $input['mobile'])->where('role', $input['role'])->lockForUpdate()->first();
            if (! $challenge || $challenge->consumed_at || $challenge->attempts >= 5 || now()->gte($challenge->expires_at)) {
                return null;
            }
            DB::table('otp_challenges')->where('id', $challenge->id)->increment('attempts');
            if (! hash_equals($challenge->digest, $this->digest($challenge->id, $input['mobile'], $input['role'], $input['code'], $local))) {
                return null;
            }
            DB::table('otp_challenges')->where('id', $challenge->id)->update(['consumed_at' => now()]);
            // Local acceptance auto-provisions only non-admin roles; live auth remains fail-closed.
            if ($registration || $local) {
                DB::table('accounts')->insertOrIgnore(['mobile' => $input['mobile'], 'display_name' => $registration ? $input['displayName'] : 'کاربر پرتایم', 'active' => true, 'created_at' => now(), 'updated_at' => now()]);
            }
            $account = Account::query()->where('mobile', $input['mobile'])->lockForUpdate()->first();
            if (! $account || ! $account->active) {
                return null;
            }
            if ($registration || $local) {
                DB::table('account_roles')->insertOrIgnore(['account_id' => $account->id, 'role' => $input['role']]);
            } elseif (! DB::table('account_roles')->where('account_id', $account->id)->where('role', $input['role'])->exists()) {
                return null;
            }

            return $account;
        }, 3);
    }

    public function admin(string $username, string $password): ?object
    {
        $account = Account::query()->where('username', $username)->where('active', true)->whereExists(fn ($q) => $q->selectRaw('1')->from('account_roles')->whereColumn('account_roles.account_id', 'accounts.id')->where('role', 'admin'))->first();
        if (! $account || ! $account->password) {
            Hash::make($password);

            return null;
        }
        if (! Hash::check($password, $account->password)) {
            return null;
        }

        return $account;
    }

    public function identity(object $account, string $role): array
    {
        return ['accountId' => (string) ($account->account_id ?? $account->id), 'role' => $role, 'displayName' => $account->display_name, 'maskedMobile' => $account->mobile ? '••••'.substr($account->mobile, -4) : null];
    }

    public function signIn(Request $r, object $account, string $role)
    {
        $token = bin2hex(random_bytes(32));
        DB::transaction(function () use ($r, $account, $role, $token) {
            $old = $r->cookie('pertime_'.$role);
            if (is_string($old)) {
                DB::table('panel_sessions')->where('digest', hash('sha256', $old))->where('role', $role)->update(['revoked_at' => now()]);
            }
            PanelSession::query()->create(['account_id' => $account->id, 'role' => $role, 'digest' => hash('sha256', $token), 'expires_at' => now()->addHours(config('pertime.session_hours'))]);
        });

        return response()->json($this->identity($account, $role))->cookie('pertime_'.$role, $token, config('pertime.session_hours') * 60, '/', null, ! app()->environment('local', 'testing') || $r->isSecure(), true, false, 'strict');
    }
}
