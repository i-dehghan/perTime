<?php

namespace App\Modules\Identity;

use App\Support\Actor;
use App\Support\LocalRequest;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class IdentityController
{
    public function __construct(private IdentityService $service) {}

    public function mode(Request $r)
    {
        return ['testAuthentication' => LocalRequest::allowsOtpFixture($r), 'adminPasswordEnabled' => true, 'independentSessions' => true];
    }

    public function mobile(Request $r)
    {
        Mobile::normalize($r->validate(['mobile' => 'required|string|max:32'])['mobile']);

        return response()->noContent();
    }

    public function issue(Request $r)
    {
        $data = $r->validate(['mobile' => 'required|string|max:32', 'role' => 'required|in:customer,provider']);

        abort_if($r->header('X-PerTime-Panel') && $r->header('X-PerTime-Panel') !== $data['role'], 403);

        return $this->service->issue($r, Mobile::normalize($data['mobile']), $data['role']);
    }

    public function verify(Request $r, ?string $registerRole = null)
    {
        $data = $r->validate(['mobile' => 'required|string|max:32', 'role' => 'required|in:customer,provider', 'challengeId' => 'required|uuid', 'code' => 'required|string|regex:/^[0-9]{4}$/D', 'displayName' => $registerRole ? 'required|string|max:100' : 'nullable|string|max:100']);
        abort_if($r->header('X-PerTime-Panel') && $r->header('X-PerTime-Panel') !== $data['role'], 403);
        abort_if($registerRole && $data['role'] !== $registerRole, 403);
        $data['mobile'] = Mobile::normalize($data['mobile']);
        $account = $this->service->verify($r, $data, $registerRole !== null);
        abort_unless($account, 401, 'کد یا حساب معتبر نیست.');

        return $this->service->signIn($r, $account, $data['role']);
    }

    public function registerCustomer(Request $r)
    {
        return $this->verify($r, 'customer');
    }

    public function registerProvider(Request $r)
    {
        return $this->verify($r, 'provider');
    }

    public function admin(Request $r)
    {
        $data = $r->validate(['username' => 'required|string|max:120', 'password' => 'required|string|max:128']);
        abort_if($r->header('X-PerTime-Panel') && $r->header('X-PerTime-Panel') !== 'admin', 403);
        $account = $this->service->admin($data['username'], $data['password']);
        abort_unless($account, 401, 'نام کاربری یا رمز عبور معتبر نیست.');

        return $this->service->signIn($r, $account, 'admin');
    }

    public function me(Request $r)
    {
        return $this->service->identity($r->attributes->get('identity'), Actor::role($r));
    }

    public function logout(Request $r)
    {
        DB::table('panel_sessions')->where('id', $r->attributes->get('panelSessionId'))->update(['revoked_at' => now()]);

        return response()->noContent()->cookie('pertime_'.Actor::role($r), '', -1, '/', null, ! app()->environment('local', 'testing') || $r->isSecure(), true, false, 'strict');
    }
}
