<?php

namespace App\Modules\Notifications;

use Illuminate\Support\Facades\DB;
use LogicException;

/**
 * Durable, deliberately content-free invalidation marker scoped to an actor and role.
 * Advance in the same booking transaction; never publish an uncommitted
 * booking. A separate transport connection reads only committed revisions.
 */
final class BookingRevision
{
    public static function changed(int $customerId, int $providerId): void
    {
        if (DB::transactionLevel() < 1) {
            throw new LogicException('Booking revision must join the booking transaction.');
        }
        foreach ([[$customerId, 'customer'], [$providerId, 'provider']] as [$accountId, $role]) {
            $key = ['account_id' => $accountId, 'role' => $role];
            DB::table('booking_realtime_revisions')->insertOrIgnore($key + ['revision' => 0]);
            DB::table('booking_realtime_revisions')->where($key)->increment('revision');
        }
    }

    public static function current(int $accountId, string $role): string
    {
        if (! in_array($role, ['customer', 'provider'], true)) {
            throw new LogicException('Invalid booking revision role.');
        }

        return (string) (DB::table('booking_realtime_revisions')->where('account_id', $accountId)->where('role', $role)->value('revision') ?? 0);
    }
}
