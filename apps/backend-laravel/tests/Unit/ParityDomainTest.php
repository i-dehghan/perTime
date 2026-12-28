<?php

namespace Tests\Unit;

use App\Modules\Notifications\Domain\AppointmentReminderPolicy;
use App\Modules\Notifications\Domain\PushDestination;
use App\Modules\Scheduling\Domain\RecentBookingWindow;
use App\Modules\Visits\Domain\ServiceRecurrence;
use DateTimeImmutable;
use PHPUnit\Framework\TestCase;

final class ParityDomainTest extends TestCase
{
    public function test_recurrence_units_and_tehran_day_boundaries(): void
    {
        $now = new DateTimeImmutable('2026-12-28T15:00:00+03:30');
        $hour = ServiceRecurrence::calculate('2026-12-27', '23:30', 3, 'hour', null, $now);
        $this->assertSame('2026-12-27 23:00:00', $hour['base_due_at_utc']);
        $this->assertSame('2026-12-28', $hour['base_due']);
        $this->assertNull(ServiceRecurrence::calculate('2026-12-27', null, 3, 'hour', null, $now));
        // 1405/06/31 -> 1405/07/30, clamped to Persian month end.
        $this->assertSame('2026-10-22', ServiceRecurrence::calculate('2026-09-22', null, 1, 'month', null, $now)['base_due']);
        $this->assertSame('2027-09-22', ServiceRecurrence::calculate('2026-09-22', null, 1, 'year', null, $now)['base_due']);
        $r = new RecentBookingWindow(new DateTimeImmutable('2026-12-27T21:00:00Z'));
        $this->assertSame('2026-12-28', $r->through);
        $this->assertSame('2026-12-22', $r->from);
    }

    public function test_reminder_lead_and_push_destination_security(): void
    {
        $policy = new AppointmentReminderPolicy(true, 3, 'days', true, true);
        $this->assertFalse($policy->due('2026-12-31', '10:00', new DateTimeImmutable('2026-12-28T09:59:00+03:30')));
        $this->assertTrue($policy->due('2026-12-31', '10:00', new DateTimeImmutable('2026-12-28T10:00:00+03:30')));
        $this->assertFalse($policy->due('2026-12-31', '10:00', new DateTimeImmutable('2026-12-31T10:00:00+03:30')));
        $this->assertFalse((new AppointmentReminderPolicy(true, 31, 'days'))->valid());
        $key = openssl_pkey_new(['private_key_type' => OPENSSL_KEYTYPE_EC, 'curve_name' => 'prime256v1']);
        $details = openssl_pkey_get_details($key)['ec'];
        $encode = fn ($s) => rtrim(strtr(base64_encode($s), '+/', '-_'), '=');
        $destination = ['endpoint' => 'https://fcm.googleapis.com/fcm/send/testing', 'publicKey' => $encode("\x04".str_pad($details['x'], 32, "\0", STR_PAD_LEFT).str_pad($details['y'], 32, "\0", STR_PAD_LEFT)), 'authSecret' => $encode(random_bytes(16))];
        $this->assertTrue(PushDestination::valid($destination));
        $this->assertFalse(PushDestination::valid(array_replace($destination, ['endpoint' => 'https://fcm.googleapis.com.evil.example/fcm/send/testing'])));
        $this->assertFalse(PushDestination::valid(array_replace($destination, ['endpoint' => 'https://127.0.0.1/admin'])));
    }
}
