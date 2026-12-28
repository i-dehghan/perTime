<?php

namespace App\Modules\Notifications\Realtime;

use App\Modules\Notifications\BookingRevision;
use App\Support\Actor;
use Illuminate\Http\Request;

final class BookingRevisionController
{
    public function __invoke(Request $request): array
    {
        abort_if($request->header('Sec-Fetch-Site') === 'cross-site', 403);
        if ($origin = $request->header('Origin')) {
            abort_unless($origin === $request->getSchemeAndHttpHost(), 403);
        }

        // PanelMiddleware selects the validated role cookie, verifies expiry,
        // revocation, active account and role membership on every probe.
        return ['revision' => BookingRevision::current(Actor::id($request), Actor::role($request))];
    }
}
