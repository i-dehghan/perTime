<?php

namespace App\Support;

use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class Actor
{
    public static function id(Request $request): int
    {
        return (int) $request->attributes->get('accountId');
    }

    public static function role(Request $request): string
    {
        return (string) $request->attributes->get('role');
    }

    public static function business(Request $request, int|string $businessId, bool $lock = false): object
    {
        $query = DB::table('businesses')->where('id', $businessId)->where('active', true);
        if (self::role($request) === 'provider') {
            $query->where('owner_id', self::id($request));
        } elseif (self::role($request) === 'customer') {
            $query->whereExists(fn ($q) => $q->selectRaw('1')->from('relationships')->whereColumn('relationships.business_id', 'businesses.id')->where('relationships.customer_id', self::id($request))->where('relationships.state', 'granted'));
        } else {
            abort(403);
        }
        if ($lock) {
            $query->lockForUpdate();
        }

        return $query->first() ?? abort(404);
    }

    public static function notify(int $accountId, string $role, string $kind, string $title, string $body): void
    {
        DB::table('notifications')->insert(['account_id' => $accountId, 'role' => $role, 'kind' => $kind, 'title' => $title, 'body' => $body, 'created_at' => now(), 'updated_at' => now()]);
    }
}
