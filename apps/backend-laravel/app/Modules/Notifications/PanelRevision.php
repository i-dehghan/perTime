<?php

namespace App\Modules\Notifications;

use Illuminate\Support\Facades\DB;
use LogicException;

/** Existing authenticated content-free panel invalidation channel, shared by booking and membership mutations. */
final class PanelRevision
{
    public static function changed(int $customerId, int $providerId): void
    {
        if (DB::transactionLevel() < 1) {
            throw new LogicException('Panel revision must join the transaction.');
        }
        // Retain original storage and socket contract for existing deployed clients.
        foreach ([[$customerId, 'customer'], [$providerId, 'provider']] as [$accountId, $role]) {
            $key = ['account_id' => $accountId, 'role' => $role];
            DB::table('booking_realtime_revisions')->insertOrIgnore($key + ['revision' => 0]);
            DB::table('booking_realtime_revisions')->where($key)->increment('revision');
        }
    }

    public static function current(int $accountId, string $role): string
    {
        if (! in_array($role, ['customer', 'provider'], true)) {
            throw new LogicException('Invalid panel revision role.');
        }

        return (string) (DB::table('booking_realtime_revisions')->where('account_id', $accountId)->where('role', $role)->value('revision') ?? 0);
    }
}
