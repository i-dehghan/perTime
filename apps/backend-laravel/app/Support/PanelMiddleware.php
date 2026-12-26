<?php

namespace App\Support;

use Closure;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Symfony\Component\HttpFoundation\Response;

final class PanelMiddleware
{
    public function handle(Request $r, Closure $next, ?string $required = null): Response
    {
        $role = $required ?? $r->header('X-PerTime-Panel');
        abort_unless(in_array($role, ['customer', 'provider', 'admin'], true), 401);
        abort_if($r->header('X-PerTime-Panel') && $r->header('X-PerTime-Panel') !== $role, 403);
        $token = $r->cookie('pertime_'.$role);
        abort_unless(is_string($token) && preg_match('/^[a-f0-9]{64}$/D', $token), 401);
        $session = DB::table('panel_sessions as s')->join('accounts as a', 'a.id', '=', 's.account_id')
            ->join('account_roles as ar', function ($join) {
                $join->on('ar.account_id', '=', 's.account_id')->on('ar.role', '=', 's.role');
            })
            ->where('s.digest', hash('sha256', $token))->where('s.role', $role)->whereNull('s.revoked_at')
            ->where('s.expires_at', '>', now())->where('a.active', true)->select('s.id', 's.account_id', 'a.display_name', 'a.mobile')->first();
        abort_unless($session, 401);
        $r->attributes->set('accountId', $session->account_id);
        $r->attributes->set('role', $role);
        $r->attributes->set('panelSessionId', $session->id);
        $r->attributes->set('identity', $session);

        return $next($r);
    }
}
