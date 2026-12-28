<?php

namespace App\Modules\Membership\Domain;

/** An invitation and a self-request require consent from opposite actors. */
final class RelationshipConsent
{
    public const PROVIDER = 'provider';

    public const CUSTOMER = 'customer';

    public static function decisionAllowed(string $origin, string $role, string $current, string $target): bool
    {
        // Existing customer revocation applies to either granted relationship.
        if ($target === 'revoked') {
            return $role === self::CUSTOMER && in_array($current, ['granted', 'revoked'], true);
        }
        if (! in_array($target, ['granted', 'rejected'], true) || ! in_array($origin, [self::PROVIDER, self::CUSTOMER], true)) {
            return false;
        }

        return $role !== $origin && in_array($role, [self::PROVIDER, self::CUSTOMER], true) && ($current === 'pending' || $current === $target);
    }
}
