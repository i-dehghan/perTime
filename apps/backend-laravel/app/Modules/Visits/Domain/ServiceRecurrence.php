<?php

namespace App\Modules\Visits\Domain;

use DateTimeImmutable;
use DateTimeZone;
use IntlCalendar;

/** Persian calendar recurrence is a separate rule from booked duration. */
final class ServiceRecurrence
{
    private const MAX = ['hour' => 3650, 'day' => 3650, 'month' => 120, 'year' => 10];

    public static function valid(int $count, string $unit): bool
    {
        return $count >= 1 && $count <= (self::MAX[$unit] ?? 0);
    }

    /** Reject skipped and doubled historical Tehran wall times instead of guessing. */
    public static function localInstant(string $date, string $time): ?DateTimeImmutable
    {
        $zone = new DateTimeZone('Asia/Tehran');
        $wall = DateTimeImmutable::createFromFormat('!Y-m-d H:i', "$date $time", new DateTimeZone('UTC'));
        if (! $wall || $wall->format('Y-m-d H:i') !== "$date $time") {
            return null;
        }
        $stamp = $wall->getTimestamp();
        $matches = [];
        foreach ($zone->getTransitions($stamp - 172800, $stamp + 172800) as $transition) {
            $candidate = (new DateTimeImmutable('@'.($stamp - $transition['offset'])))->setTimezone($zone);
            if ($candidate->format('Y-m-d H:i') === "$date $time") {
                $matches[$candidate->getTimestamp()] = $candidate;
            }
        }

        return count($matches) === 1 ? reset($matches) : null;
    }

    public static function calculate(string $date, ?string $time, int $count, string $unit, ?string $override, DateTimeImmutable $now): ?array
    {
        $zone = new DateTimeZone('Asia/Tehran');
        $now = $now->setTimezone($zone);
        if (! self::valid($count, $unit) || $date < '2000-01-01' || $date > $now->format('Y-m-d') || ($override !== null && ($override <= $date || $override > '2100-12-31'))) {
            return null;
        }
        if ($unit === 'hour') {
            $visited = $time === null ? null : self::localInstant($date, $time);
            if (! $visited || $visited > $now) {
                return null;
            }
            $base = (new DateTimeImmutable('@'.($visited->getTimestamp() + $count * 3600)))->setTimezone($zone);
            $provider = $override === null ? $base : self::localInstant($override, $base->format('H:i'));
            if (! $provider || $provider <= $visited || $base->format('Y-m-d') > '2100-12-31') {
                return null;
            }
            $utc = new DateTimeZone('UTC');

            return ['base_due' => $base->format('Y-m-d'), 'provider_due' => $provider->format('Y-m-d'),
                'visited_at_utc' => $visited->setTimezone($utc)->format('Y-m-d H:i:s'), 'base_due_at_utc' => $base->setTimezone($utc)->format('Y-m-d H:i:s'), 'provider_due_at_utc' => $provider->setTimezone($utc)->format('Y-m-d H:i:s')];
        }
        if ($time !== null) {
            return null;
        }
        $visited = new DateTimeImmutable("$date 12:00", $zone);
        if ($unit === 'day') {
            $baseDate = $visited->modify("+$count days")->format('Y-m-d');
        } else {
            // IntlCalendar uses the Persian calendar, with end-of-month clamping.
            $calendar = IntlCalendar::createInstance('Asia/Tehran', 'fa_IR@calendar=persian');
            $calendar->setTime((float) $visited->getTimestamp() * 1000);
            $calendar->add($unit === 'month' ? IntlCalendar::FIELD_MONTH : IntlCalendar::FIELD_YEAR, $count);
            $baseDate = (new DateTimeImmutable('@'.(int) ($calendar->getTime() / 1000)))->setTimezone($zone)->format('Y-m-d');
        }
        if ($baseDate > '2100-12-31') {
            return null;
        }

        return ['base_due' => $baseDate, 'provider_due' => $override ?? $baseDate, 'visited_at_utc' => null, 'base_due_at_utc' => null, 'provider_due_at_utc' => null];
    }

    /** Preferred weekdays affect a due date only, not the snapshotted wall-clock time. */
    public static function effectiveDate(object $visit): DateTimeImmutable
    {
        $zone = new DateTimeZone('Asia/Tehran');
        $raw = $visit->provider_due_at_utc ?? null;
        $precise = $raw !== null;
        $due = $precise ? (new DateTimeImmutable($raw, new DateTimeZone('UTC')))->setTimezone($zone) : new DateTimeImmutable($visit->provider_due.' 00:00', $zone);
        if ($visit->customer_override ?? null) {
            $day = $visit->customer_override;
        } else {
            $day = $due->format('Y-m-d');
            $mask = (int) ($visit->weekdays ?? 0);
            if ($mask) {
                for ($i = 0; $i < 7; $i++) {
                    if ($mask & (1 << (int) $due->format('w'))) {
                        break;
                    }
                    $due = $due->modify('+1 day');
                }
                $day = $due->format('Y-m-d');
            }
        }

        return new DateTimeImmutable($day.' '.$due->format('H:i:s'), $zone);
    }
}
