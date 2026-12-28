<?php

namespace App\Modules\Notifications;

/** Backward-compatible booking boundary; the role-scoped transport carries no private data. */
final class BookingRevision
{
    public static function changed(int $customerId, int $providerId): void
    {
        PanelRevision::changed($customerId, $providerId);
    }

    public static function current(int $accountId, string $role): string
    {
        return PanelRevision::current($accountId, $role);
    }
}
