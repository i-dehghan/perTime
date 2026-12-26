<?php

namespace App\Support;

use Closure;
use Illuminate\Http\Request;
use Symfony\Component\HttpFoundation\Response;

final class ApiSecurity
{
    public function handle(Request $request, Closure $next): Response
    {
        if (! $request->isMethodSafe()) {
            abort_unless($request->header('X-PerTime-Identity') === '1', 403);
            abort_if($request->header('Sec-Fetch-Site') === 'cross-site', 403);
            if ($origin = $request->header('Origin')) {
                $site = parse_url($origin);
                $allowed = $origin === $request->getSchemeAndHttpHost() ||
                    (LocalRequest::isLoopback($request) && (LocalRequest::allows($request) || in_array($site['port'] ?? 0, [4200, 4173], true))
                        && in_array($site['host'] ?? '', ['localhost', '127.0.0.1', '::1', '[::1]'], true)
                        && in_array($site['scheme'] ?? '', ['http', 'https'], true));
                abort_unless($allowed, 403);
            }
        }
        $response = $next($request);
        $response->headers->set('Cache-Control', 'no-store, private');
        $response->headers->set('X-Content-Type-Options', 'nosniff');

        return $response;
    }
}
