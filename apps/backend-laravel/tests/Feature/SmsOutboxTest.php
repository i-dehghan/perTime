<?php

namespace Tests\Feature;

use App\Modules\Commercial\AppointmentSmsOutbox;
use App\Modules\Commercial\KavenegarReminderTransport;
use App\Modules\Commercial\ReminderSmsOutbox;
use App\Modules\Commercial\ReminderTransport;
use App\Modules\Notifications\AppointmentReminders;
use Database\Seeders\DevelopmentSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Http;
use Illuminate\Support\Str;
use Tests\TestCase;

final class SmsOutboxTest extends TestCase
{
    use RefreshDatabase;

    public function test_real_transport_is_disabled_and_never_uses_sandbox_money(): void
    {
        Http::fake();
        config(['pertime.local_test_auth' => true, 'pertime.kavenegar_reminder_enabled' => true]);
        $this->assertFalse(app(KavenegarReminderTransport::class)->enabled());
        $this->assertSame(0, app(ReminderSmsOutbox::class)->dispatch());
        Http::assertNothingSent();
    }

    public function test_transport_contract_only_uses_exact_local_id_and_no_retries(): void
    {
        $this->app->instance('env', 'production');
        config(['database.default' => 'pgsql', 'pertime.local_test_auth' => false, 'pertime.kavenegar_reminder_enabled' => true,
            'pertime.kavenegar_api_key' => 'isolatedtestkey', 'pertime.kavenegar_sender' => '10001234', 'pertime.sms_cutover_utc' => '2026-01-01T00:00:00Z']);
        Http::fake([
            'https://api.kavenegar.com/*/sms/send.json/*' => Http::response(['return' => ['status' => 200], 'entries' => [['messageid' => 12345]]]),
            'https://api.kavenegar.com/*/sms/statuslocalmessageid.json' => Http::response(['return' => ['status' => 200], 'entries' => [['messageid' => 12345, 'localid' => '999', 'status' => 5]]]),
        ]);
        try {
            $transport = app(KavenegarReminderTransport::class);
            $this->assertTrue($transport->enabled());
            $this->assertSame(12345, $transport->send('09000004001', 'آزمون بدون ارسال', 123));
            $this->assertNull($transport->lookup(123));
            Http::assertSentCount(2);
            Http::assertSent(fn ($r) => str_contains($r->url(), '/sms/send.json/') && $r['localid'] === '123' && $r['sender'] === '10001234');
        } finally {
            config(['database.default' => 'sqlite']);
            $this->app->instance('env', 'testing');
        }
    }

    public function test_claim_unknown_and_reconcile_only_once(): void
    {
        config(['pertime.local_test_auth' => true, 'pertime.sms_cutover_utc' => now()->subHour()->utc()->format('Y-m-d\TH:i:s\Z')]);
        $this->seed(DevelopmentSeeder::class);
        $visit = DB::table('visits')->orderBy('id')->first();
        $business = DB::table('businesses')->where('id', $visit->business_id)->first();
        DB::table('reminder_preferences')->insert(['business_id' => $business->id, 'customer_id' => $visit->customer_id, 'weekdays' => 0, 'lead_days' => 3, 'enabled' => true, 'sms_enabled' => true, 'created_at' => now(), 'updated_at' => now()]);
        $reminder = DB::table('reminder_dispatches')->insertGetId(['visit_id' => $visit->id, 'effective_due' => $visit->provider_due, 'channel' => 'internal', 'created_at' => now(), 'updated_at' => now()]);
        DB::table('sms_tariff_revisions')->insert(['actor_id' => $business->owner_id, 'amount_rial' => 500, 'created_at' => now(), 'updated_at' => now()]);
        $credit = DB::table('payment_intents')->insertGetId(['business_id' => $business->id, 'actor_id' => $business->owner_id, 'request_id' => (string) Str::uuid(), 'purpose' => 'wallet', 'gateway' => 'pertime-sandbox', 'amount_rial' => 1000, 'state' => 'settled', 'gateway_state' => 'paid', 'created_at' => now(), 'updated_at' => now(), 'settled_at' => now()]);
        DB::table('wallet_entries')->insert(['business_id' => $business->id, 'payment_id' => $credit, 'kind' => 'credit', 'amount_rial' => 1000, 'balance_after_rial' => 1000, 'created_at' => now(), 'updated_at' => now()]);
        $fake = new class implements ReminderTransport
        {
            public int $calls = 0;

            public ?int $providerId = null;

            public function enabled(): bool
            {
                return true;
            }

            public function send(string $mobile, string $message, int $localId): ?int
            {
                $this->calls++;

                return null;
            }

            public function lookup(int $localId): ?array
            {
                return ['status' => 5, 'providerId' => $this->providerId];
            }
        };
        $outbox = new ReminderSmsOutbox($fake);
        $this->assertSame(0, $outbox->dispatch());
        $this->assertSame(0, $fake->calls);
        // Test-only verified provider fixture; not a user-facing funding API.
        DB::table('payment_intents')->where('id', $credit)->update(['gateway' => 'isolated-test-provider']);
        $this->assertSame(1, $outbox->dispatch());
        $this->assertSame(1, $fake->calls);
        $this->assertDatabaseHas('sms_deliveries', ['reminder_id' => $reminder, 'state' => 'unknown', 'charge_rial' => 500]);
        $this->assertSame(['settled' => 0, 'held' => 500], ReminderSmsOutbox::charges($business->id));
        $this->assertSame(0, $outbox->dispatch());
        $this->assertSame(1, $fake->calls);
        DB::table('sms_deliveries')->where('reminder_id', $reminder)->update(['created_at' => now()->subMinutes(3)]);
        $this->assertSame(1, $outbox->reconcile());
        $this->assertSame(['settled' => 0, 'held' => 500], ReminderSmsOutbox::charges($business->id));
        DB::table('sms_deliveries')->where('reminder_id', $reminder)->update(['last_status_at' => now()->subMinutes(3)]);
        $fake->providerId = 987654321;
        $this->assertSame(1, $outbox->reconcile());
        $this->assertSame(['settled' => 500, 'held' => 0], ReminderSmsOutbox::charges($business->id));
        $this->assertSame(0, $outbox->reconcile());
        $this->assertDatabaseCount('sms_deliveries', 1);
    }

    public function test_appointment_sms_uses_shared_wallet_and_never_blindly_resends(): void
    {
        config(['pertime.local_test_auth' => true, 'pertime.sms_cutover_utc' => now()->subHour()->utc()->format('Y-m-d\TH:i:s\Z')]);
        $this->seed(DevelopmentSeeder::class);
        $visit = DB::table('visits')->first();
        $business = DB::table('businesses')->where('id', $visit->business_id)->first();
        $booking = DB::table('bookings')->insertGetId(['business_id' => $business->id, 'customer_id' => $visit->customer_id, 'service_id' => $visit->service_id, 'date' => now('Asia/Tehran')->addDay()->toDateString(), 'start_time' => '11:00', 'end_time' => '11:30', 'status' => 'accepted', 'created_at' => now(), 'updated_at' => now()]);
        DB::table('appointment_reminders')->insert(['booking_id' => $booking, 'enabled' => true, 'amount' => 3, 'unit' => 'days', 'sms_enabled' => true, 'push_enabled' => false, 'created_at' => now(), 'updated_at' => now()]);
        $reminders = app(AppointmentReminders::class);
        $this->assertSame(1, $reminders->generate());
        $dispatch = DB::table('appointment_reminder_dispatches')->value('id');
        DB::table('sms_tariff_revisions')->insert(['actor_id' => $business->owner_id, 'amount_rial' => 500, 'created_at' => now(), 'updated_at' => now()]);
        $credit = DB::table('payment_intents')->insertGetId(['business_id' => $business->id, 'actor_id' => $business->owner_id, 'request_id' => (string) Str::uuid(), 'purpose' => 'wallet', 'gateway' => 'pertime-sandbox', 'amount_rial' => 1000, 'state' => 'settled', 'gateway_state' => 'paid', 'created_at' => now(), 'updated_at' => now(), 'settled_at' => now()]);
        DB::table('wallet_entries')->insert(['business_id' => $business->id, 'payment_id' => $credit, 'kind' => 'credit', 'amount_rial' => 1000, 'balance_after_rial' => 1000, 'created_at' => now(), 'updated_at' => now()]);
        $fake = new class implements ReminderTransport
        {
            public int $calls = 0;

            public ?int $providerId = null;

            public function enabled(): bool
            {
                return true;
            }

            public function send(string $mobile, string $message, int $localId): ?int
            {
                $this->calls++;

                return null;
            }

            public function lookup(int $localId): ?array
            {
                return ['status' => 5, 'providerId' => $this->providerId];
            }
        };
        $ledger = new ReminderSmsOutbox($fake);
        $worker = new AppointmentSmsOutbox($reminders, $fake, $ledger);
        $this->assertSame(0, $worker->dispatch());
        $this->assertSame(0, $fake->calls);
        // Test-only verified provider fixture, never a public funding endpoint.
        DB::table('payment_intents')->where('id', $credit)->update(['gateway' => 'isolated-test-provider']);
        $this->assertSame(1, $worker->dispatch());
        $this->assertSame(1, $fake->calls);
        $this->assertDatabaseHas('sms_deliveries', ['appointment_dispatch_id' => $dispatch, 'reminder_id' => null, 'state' => 'unknown', 'charge_rial' => 500]);
        $this->assertSame(['settled' => 0, 'held' => 500], ReminderSmsOutbox::charges($business->id));
        $this->assertSame(0, $worker->dispatch());
        DB::table('sms_deliveries')->where('appointment_dispatch_id', $dispatch)->update(['created_at' => now()->subMinutes(3)]);
        $fake->providerId = 987654321;
        $this->assertSame(1, $ledger->reconcile());
        $this->assertSame(['settled' => 500, 'held' => 0], ReminderSmsOutbox::charges($business->id));
        $this->assertSame(0, $ledger->reconcile());
        $this->assertSame(1, $fake->calls);
    }
}
