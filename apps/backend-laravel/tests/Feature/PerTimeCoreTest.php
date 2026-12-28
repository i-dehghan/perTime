<?php

namespace Tests\Feature;

use App\Modules\Notifications\AppointmentReminders;
use App\Modules\Notifications\PushTransport;
use App\Modules\Scheduling\CapacityService;
use Database\Seeders\DevelopmentSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Http;
use Illuminate\Support\Str;
use Tests\TestCase;

final class PerTimeCoreTest extends TestCase
{
    use RefreshDatabase;

    protected function setUp(): void
    {
        parent::setUp();
        config(['pertime.local_test_auth' => true, 'pertime.otp_resend_seconds' => 0, 'app.key' => 'base64:'.base64_encode(random_bytes(32))]);
        $this->seed(DevelopmentSeeder::class);
    }

    private function identity(string $mobile, string $role): array
    {
        $headers = ['X-PerTime-Identity' => '1', 'X-PerTime-Panel' => $role];
        $challenge = $this->postJson('/api/v1/identity/otp/request', ['mobile' => $mobile, 'role' => $role], $headers)->assertOk()->json();
        $response = $this->postJson('/api/v1/identity/otp/verify', ['mobile' => $mobile, 'role' => $role, 'challengeId' => $challenge['challengeId'], 'code' => $challenge['testCode']], $headers)->assertOk();
        $cookie = collect($response->headers->getCookies())->first(fn ($c) => $c->getName() === 'pertime_'.$role);
        $this->assertNotNull($cookie);
        $this->assertTrue($cookie->isHttpOnly());
        $this->assertSame('strict', $cookie->getSameSite());

        return [$response->json('accountId'), $cookie->getValue(), $challenge];
    }

    private function panel(string $role, string $token): self
    {
        return $this->withCredentials()->withUnencryptedCookie('pertime_'.$role, $token)->withHeaders(['X-PerTime-Panel' => $role, 'X-PerTime-Identity' => '1']);
    }

    public function test_otp_is_digest_only_non_replayable_and_panel_sessions_are_independent(): void
    {
        [$customer,$ct,$otp] = $this->identity('۰۹۰۰۰۰۰۴۰۰۱', 'customer');
        $this->assertDatabaseMissing('otp_challenges', ['digest' => $otp['testCode']]);
        $this->postJson('/api/v1/identity/otp/verify', ['mobile' => '09000004001', 'role' => 'customer', 'challengeId' => $otp['challengeId'], 'code' => $otp['testCode']], ['X-PerTime-Identity' => '1'])->assertUnauthorized();
        [$provider,$pt] = $this->identity('09000005001', 'provider');
        $this->panel('provider', $pt)->getJson('/api/v1/identity/me')->assertOk()->assertJsonPath('accountId', $provider);
        $this->getJson('/api/v1/operations/customer/businesses')->assertForbidden();
        $this->panel('customer', $ct)->postJson('/api/v1/identity/logout')->assertNoContent();
        $this->getJson('/api/v1/identity/me')->assertUnauthorized();
        $this->panel('provider', $pt)->getJson('/api/v1/identity/me')->assertOk();
    }

    public function test_fixture_only_mobile_validation_and_csrf(): void
    {
        $this->postJson('/api/v1/identity/otp/request', ['mobile' => '09000004001', 'role' => 'customer'])->assertForbidden();
        $this->postJson('/api/v1/identity/mobile-format', ['mobile' => "09000004\n001"], ['X-PerTime-Identity' => '1'])->assertUnprocessable();
        $this->postJson('/api/v1/identity/mobile-format', ['mobile' => '+٩٨٩٠٠٠٠٠٤٠٠١'], ['X-PerTime-Identity' => '1'])->assertNoContent();
        $this->postJson('/api/v1/identity/mobile-format', ['mobile' => '09600004001'], ['X-PerTime-Identity' => '1'])->assertUnprocessable();
        $this->postJson('/api/v1/identity/otp/request', ['mobile' => '09000004001', 'role' => 'customer'], ['X-PerTime-Identity' => '1', 'Origin' => 'https://malicious.test'])->assertForbidden();
        config(['pertime.local_test_auth' => false]);
        $this->postJson('/api/v1/identity/otp/request', ['mobile' => '09000004001', 'role' => 'customer'], ['X-PerTime-Identity' => '1'])->assertServiceUnavailable();
    }

    public function test_explore_member_first_and_private_data_not_disclosed(): void
    {
        [$id,$token] = $this->identity('09000004001', 'customer');
        $this->panel('customer', $token);
        $page = $this->getJson('/api/v1/operations/customer/explore?size=2')->assertOk()->assertJsonPath('hasMore', true)->json();
        $this->assertTrue($page['items'][0]['isMember']);
        $last = $page['items'][1];
        $seen = array_column($page['items'], 'id');
        do {
            $page = $this->getJson('/api/v1/operations/customer/explore?size=2&afterId='.$last['id'].'&afterMember='.($last['isMember'] ? 'true' : 'false'))->assertOk()->json();
            foreach ($page['items'] as $item) {
                $this->assertNotContains($item['id'], $seen);
                $seen[] = $item['id'];
                if (! $item['isMember']) {
                    $this->assertArrayNotHasKey('address', $item);
                    $this->assertFalse($item['hasPhoto']);
                    $this->getJson('/api/v1/operations/customer/businesses/'.$item['id'].'/booking-options')->assertNotFound();
                }
            }
            $last = end($page['items']);
        } while ($page['hasMore']);
        $this->assertCount(14, $seen);
    }

    public function test_qr_invitation_requires_consent_and_check_in_is_separate_single_use(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $bid = DB::table('businesses')->where('owner_id', $owner)->value('id');
        $invite = $this->panel('provider', $pt)->postJson("/api/v1/operations/provider/businesses/$bid/relationships/qr/issue")->assertOk()->json('code');
        [$customer,$ct] = $this->identity('09000004012', 'customer');
        $this->panel('customer', $ct);
        $rid = $this->postJson('/api/v1/operations/customer/relationships/qr/redeem', ['code' => $invite])->assertOk()->json('id');
        $this->assertDatabaseHas('relationships', ['id' => $rid, 'state' => 'pending', 'customer_id' => null]);
        $this->getJson("/api/v1/operations/customer/businesses/$bid/booking-options")->assertNotFound();
        $this->postJson('/api/v1/operations/customer/relationships/qr/redeem', ['code' => $invite])->assertNotFound();
        $this->postJson("/api/v1/operations/customer/relationships/$rid/decision", ['state' => 'granted'])->assertOk();
        $this->assertDatabaseHas('relationships', ['id' => $rid, 'state' => 'granted', 'customer_id' => $customer]);
        $this->assertDatabaseHas('notifications', ['account_id' => $owner, 'kind' => 'relationship_granted']);
        $code = $this->postJson("/api/v1/operations/customer/businesses/$bid/check-in/issue")->assertOk()->json('code');
        $this->panel('provider', $pt);
        $this->postJson("/api/v1/operations/provider/businesses/$bid/check-in/redeem", ['code' => $invite])->assertNotFound();
        $this->postJson("/api/v1/operations/provider/businesses/$bid/check-in/redeem", ['code' => $code])->assertOk()->assertJsonPath('customerRelationshipId', $rid);
        $this->postJson("/api/v1/operations/provider/businesses/$bid/check-in/redeem", ['code' => $code])->assertNotFound();
    }

    public function test_public_profile_and_directional_customer_membership_lifecycle(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $bid = (int) DB::table('businesses')->where('owner_id', $owner)->value('id');
        [$foreignOwner,$foreignToken] = $this->identity('09000005002', 'provider');
        $foreignBusiness = (int) DB::table('businesses')->where('owner_id', $foreignOwner)->value('id');
        [$customer,$ct] = $this->identity('09000004012', 'customer');
        $this->panel('customer', $ct);
        $public = "/api/v1/operations/customer/explore/$bid";
        $request = '/api/v1/operations/customer/relationships/request';
        $profile = $this->getJson($public)->assertOk()->assertJsonPath('isMember', false)->assertJsonPath('membershipState', null)->assertJsonPath('direction', null)->json();
        $this->assertSame(['id', 'name', 'city', 'categoryId', 'categoryName', 'mainCategoryId', 'mainCategoryName', 'isSaved', 'isMember', 'hasPhoto', 'isMuted', 'membershipState', 'direction'], array_keys($profile));
        $this->assertFalse($profile['hasPhoto']);
        $this->getJson("/api/v1/operations/customer/businesses/$bid/photo")->assertNotFound();
        $this->getJson("/api/v1/operations/customer/businesses/$bid/visit-history")->assertNotFound();
        $this->getJson('/api/v1/operations/customer/explore/999999')->assertNotFound();
        $this->postJson($request, ['businessId' => 999999])->assertNotFound();
        DB::table('businesses')->where('id', $foreignBusiness)->update(['listed' => false]);
        $this->getJson("/api/v1/operations/customer/explore/$foreignBusiness")->assertNotFound();
        $this->postJson($request, ['businessId' => $foreignBusiness])->assertNotFound();
        DB::table('businesses')->where('id', $foreignBusiness)->update(['listed' => true]);
        $result = $this->postJson($request, ['businessId' => $bid, 'customerId' => 999999, 'direction' => 'provider', 'state' => 'granted'])->assertOk()->assertJsonPath('direction', 'customer')->assertJsonPath('state', 'pending')->json();
        $rid = $result['id'];
        $this->assertDatabaseHas('relationships', ['id' => $rid, 'business_id' => $bid, 'customer_id' => $customer, 'state' => 'pending', 'direction' => 'customer', 'consented_at' => null]);
        $this->postJson($request, ['businessId' => $bid])->assertOk()->assertJsonPath('id', $rid)->assertJsonPath('direction', 'customer');
        $this->assertSame(1, DB::table('consent_events')->where('relationship_id', $rid)->count());
        $this->assertSame(1, DB::table('notifications')->where(['account_id' => $owner, 'kind' => 'relationship_customer_pending'])->count());
        $this->assertDatabaseHas('booking_realtime_revisions', ['account_id' => $owner, 'role' => 'provider', 'revision' => 1]);
        $this->getJson($public)->assertOk()->assertJsonPath('membershipState', 'pending')->assertJsonPath('direction', 'customer')->assertJsonPath('isMember', false);
        $this->getJson('/api/v1/operations/customer/explore')->assertOk()->assertJsonFragment(['id' => (string) $bid, 'membershipState' => 'pending', 'direction' => 'customer']);
        $this->getJson('/api/v1/operations/customer/relationships')->assertOk()->assertJsonFragment(['relationshipId' => $rid, 'direction' => 'customer', 'state' => 'pending']);
        $customerDecision = "/api/v1/operations/customer/relationships/$rid/decision";
        foreach (['granted', 'rejected', 'revoked'] as $state) {
            $this->postJson($customerDecision, ['state' => $state])->assertConflict();
        }
        $this->getJson("/api/v1/operations/customer/businesses/$bid/booking-options")->assertNotFound();
        $this->getJson("/api/v1/operations/customer/businesses/$bid/preferences")->assertNotFound();
        $this->postJson("/api/v1/operations/customer/businesses/$bid/check-in/issue")->assertNotFound();
        // A provider cannot make a decision for a foreign business or by changing the path ID.
        $this->panel('provider', $foreignToken)->postJson("/api/v1/operations/provider/businesses/$bid/relationships/$rid/decision", ['state' => 'granted'])->assertNotFound();
        $this->postJson("/api/v1/operations/provider/businesses/$foreignBusiness/relationships/$rid/decision", ['state' => 'granted'])->assertNotFound();
        $provider = "/api/v1/operations/provider/businesses/$bid/relationships";
        $this->panel('provider', $pt)->postJson($provider, ['mobile' => '09000004012'])->assertOk()->assertJsonPath('id', $rid)->assertJsonPath('direction', 'customer');
        $rows = $this->getJson($provider)->assertOk()->json();
        $pending = collect($rows)->firstWhere('id', $rid);
        $this->assertSame('customer', $pending['direction']);
        $this->assertSame('••••4012', $pending['mobileHint']);
        $this->assertArrayNotHasKey('mobile', $pending);
        $this->getJson("/api/v1/operations/provider/businesses/$bid/customers")->assertOk()->assertJsonMissing(['id' => (string) $customer]);
        $decision = "$provider/$rid/decision";
        $this->postJson($decision, ['state' => 'granted'])->assertOk()->assertJsonPath('state', 'granted');
        $this->postJson($decision, ['state' => 'granted'])->assertOk();
        $this->postJson($decision, ['state' => 'rejected'])->assertConflict();
        $this->assertSame(2, DB::table('consent_events')->where('relationship_id', $rid)->count());
        $this->assertSame(1, DB::table('notifications')->where(['account_id' => $customer, 'kind' => 'relationship_customer_granted'])->count());
        $this->assertDatabaseHas('consent_events', ['relationship_id' => $rid, 'actor_id' => $owner, 'state' => 'granted']);
        $this->panel('customer', $ct)->getJson($public)->assertOk()->assertJsonPath('isMember', true)->assertJsonPath('membershipState', 'granted');
        $this->getJson("/api/v1/operations/customer/businesses/$bid/booking-options")->assertOk();
        $this->postJson($request, ['businessId' => $bid])->assertConflict();
        $this->postJson($customerDecision, ['state' => 'revoked'])->assertOk();
        $this->getJson($public)->assertOk()->assertJsonPath('isMember', false)->assertJsonPath('membershipState', 'revoked');
        $this->postJson($request, ['businessId' => $bid])->assertConflict();
        $this->getJson("/api/v1/operations/customer/businesses/$bid/booking-options")->assertNotFound();
        $this->panel('provider', $pt)->postJson($decision, ['state' => 'granted'])->assertConflict();
    }

    public function test_provider_invitation_direction_replay_and_customer_request_rejection(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $bid = (int) DB::table('businesses')->where('owner_id', $owner)->value('id');
        $provider = "/api/v1/operations/provider/businesses/$bid/relationships";
        $rid = $this->panel('provider', $pt)->postJson($provider, ['mobile' => '09000004012'])->assertOk()->assertJsonPath('direction', 'provider')->json('id');
        $this->postJson("$provider/$rid/decision", ['state' => 'granted'])->assertConflict();
        [$customer,$ct] = $this->identity('09000004012', 'customer');
        $request = '/api/v1/operations/customer/relationships/request';
        $this->panel('customer', $ct)->postJson($request, ['businessId' => $bid])->assertOk()->assertJsonPath('direction', 'provider')->assertJsonPath('id', $rid);
        $this->assertDatabaseHas('relationships', ['id' => $rid, 'customer_id' => null, 'direction' => 'provider', 'state' => 'pending']);
        $this->postJson("/api/v1/operations/customer/relationships/$rid/decision", ['state' => 'rejected'])->assertOk();
        $this->postJson($request, ['businessId' => $bid])->assertConflict();
        $this->panel('provider', $pt)->postJson($provider, ['mobile' => '09000004012'])->assertConflict();
        [$other,$ot] = $this->identity('09000004011', 'customer');
        $otherRid = $this->panel('customer', $ot)->postJson($request, ['businessId' => $bid])->assertOk()->json('id');
        $this->assertSame(1, DB::table('consent_events')->where('relationship_id', $otherRid)->count());
        $this->panel('provider', $pt)->postJson("$provider/$otherRid/decision", ['state' => 'rejected'])->assertOk();
        $this->postJson("$provider/$otherRid/decision", ['state' => 'rejected'])->assertOk();
        $this->postJson("$provider/$otherRid/decision", ['state' => 'granted'])->assertConflict();
        $this->assertSame(2, DB::table('consent_events')->where('relationship_id', $otherRid)->count());
        $this->assertSame(1, DB::table('notifications')->where(['account_id' => $other, 'kind' => 'relationship_customer_rejected'])->count());
        $this->panel('customer', $ot)->getJson("/api/v1/operations/customer/explore/$bid")->assertOk()->assertJsonPath('membershipState', 'rejected')->assertJsonPath('isMember', false);
        $this->postJson($request, ['businessId' => $bid])->assertConflict();
        // Prevent approval by the very same account even if it has both product roles.
        DB::table('account_roles')->insert(['account_id' => $owner, 'role' => 'customer']);
        [$same,$sameToken] = $this->identity('09000005001', 'customer');
        $this->assertSame($owner, $same);
        $this->panel('customer', $sameToken)->postJson($request, ['businessId' => $bid])->assertConflict();
    }

    public function test_exact_slots_capacity_ownership_and_booking_status(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $bid = DB::table('businesses')->where('owner_id', $owner)->value('id');
        [$customer,$ct] = $this->identity('09000004001', 'customer');
        $service = DB::table('services')->where('business_id', $bid)->value('id');
        $date = now('Asia/Tehran')->addDays(90)->next('Monday')->toDateString();
        $this->panel('customer', $ct);
        $path = "/api/v1/operations/customer/businesses/$bid";
        $slots = $this->getJson("$path/booking-availability?date=$date&slots=true")->assertOk()->json();
        $this->assertNotEmpty($slots);
        $this->assertSame('09:00', $slots[0]['start']);
        $this->assertSame('09:30', $slots[0]['end']);
        $this->postJson("$path/bookings", ['date' => $date, 'serviceId' => $service, 'start' => '09:01', 'end' => '09:31'])->assertConflict();
        $data = ['date' => $date, 'serviceId' => $service] + $slots[0];
        $booking = $this->postJson("$path/bookings", $data)->assertOk()->json('id');
        $this->postJson("$path/bookings", $data)->assertConflict();
        $this->panel('provider', $pt)->postJson("/api/v1/operations/provider/businesses/$bid/bookings/$booking/status", ['status' => 'accepted'])->assertOk();
        $this->assertDatabaseHas('bookings', ['id' => $booking, 'status' => 'accepted']);
        [$foreign,$other] = $this->identity('09000005002', 'provider');
        $this->panel('provider', $other)->getJson("/api/v1/operations/provider/businesses/$bid/bookings")->assertNotFound();
    }

    public function test_service_specific_duration_recent_booking_and_appointment_reminder(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $bid = DB::table('businesses')->where('owner_id', $owner)->value('id');
        [$customer,$ct] = $this->identity('09000004001', 'customer');
        $service = DB::table('services')->where('business_id', $bid)->first();
        $this->panel('provider', $pt)->postJson("/api/v1/operations/provider/businesses/$bid/services/{$service->id}", ['name' => $service->name, 'intervalDays' => 3, 'recurrenceUnit' => 'month', 'durationMinutes' => 45])->assertOk();
        $this->assertDatabaseHas('services', ['id' => $service->id, 'recurrence_unit' => 'month', 'duration_minutes' => 45]);
        $date = now('Asia/Tehran')->addDays(8)->next('Monday')->toDateString();
        $this->panel('customer', $ct);
        $base = "/api/v1/operations/customer/businesses/$bid";
        $slots = $this->getJson("$base/booking-availability?date=$date&slots=true&serviceId={$service->id}")->assertOk()->json();
        $this->assertSame(['start' => '09:00', 'end' => '09:45'], $slots[0]);
        $this->assertSame(['start' => '09:30', 'end' => '10:15'], $slots[1]);
        $this->postJson("$base/bookings", ['date' => $date, 'serviceId' => $service->id, 'start' => '09:00', 'end' => '09:30'])->assertConflict();
        $booking = $this->postJson("$base/bookings", ['date' => $date, 'serviceId' => $service->id] + $slots[0])->assertOk()->json('id');
        $this->postJson("$base/bookings", ['date' => $date, 'serviceId' => $service->id] + $slots[1])->assertConflict();
        $this->getJson("$base/bookings/$booking/reminder")->assertOk()->assertJsonPath('enabled', false);
        $this->postJson("$base/bookings/$booking/reminder", ['enabled' => true, 'amount' => 30, 'unit' => 'days', 'smsEnabled' => true, 'pushEnabled' => true])->assertNoContent();
        $this->artisan('pertime:appointment-reminders')->assertSuccessful();
        $this->assertDatabaseCount('appointment_reminder_dispatches', 0);
        $this->panel('provider', $pt)->postJson("/api/v1/operations/provider/businesses/$bid/bookings/$booking/status", ['status' => 'accepted'])->assertOk();
        $this->artisan('pertime:appointment-reminders')->assertSuccessful();
        $this->artisan('pertime:appointment-reminders')->assertSuccessful();
        $this->assertDatabaseCount('appointment_reminder_dispatches', 1);
        $this->assertDatabaseHas('notifications', ['account_id' => $customer, 'kind' => 'appointment_due']);
        $this->artisan('pertime:appointment-sms-dispatch')->assertSuccessful();
        $this->artisan('pertime:appointment-push')->assertSuccessful();
        $this->assertDatabaseCount('sms_deliveries', 0);
        $this->assertDatabaseCount('appointment_push_deliveries', 0);
        $fakePush = new class implements PushTransport
        {
            public int $calls = 0;

            public function publicKey(): ?string
            {
                return 'isolated-test-key';
            }

            public function send(array $destination): string
            {
                $this->calls++;

                return 'accepted';
            }
        };
        $this->app->instance(PushTransport::class, $fakePush);
        $details = openssl_pkey_get_details(openssl_pkey_new(['private_key_type' => OPENSSL_KEYTYPE_EC, 'curve_name' => 'prime256v1']))['ec'];
        $encode = fn ($s) => rtrim(strtr(base64_encode($s), '+/', '-_'), '=');
        $destination = ['endpoint' => 'https://fcm.googleapis.com/fcm/send/isolated-test', 'publicKey' => $encode("\x04".str_pad($details['x'], 32, "\0", STR_PAD_LEFT).str_pad($details['y'], 32, "\0", STR_PAD_LEFT)), 'authSecret' => $encode(random_bytes(16))];
        $this->panel('customer', $ct)->postJson('/api/v1/operations/customer/push/subscribe', $destination)->assertNoContent();
        $savedDestination = DB::table('appointment_push_subscriptions')->value('destination');
        $this->assertStringNotContainsString($destination['endpoint'], $savedDestination);
        [$other, $otherToken] = $this->identity('09000004002', 'customer');
        $this->panel('customer', $otherToken)->postJson('/api/v1/operations/customer/push/subscribe', $destination)->assertConflict();
        $this->postJson('/api/v1/operations/customer/push/unsubscribe', ['endpoint' => $destination['endpoint']])->assertNoContent();
        $this->assertSame($savedDestination, DB::table('appointment_push_subscriptions')->value('destination'));
        $this->artisan('pertime:appointment-push')->assertSuccessful();
        $this->artisan('pertime:appointment-push')->assertSuccessful();
        $this->assertSame(1, $fakePush->calls);
        $this->assertDatabaseCount('appointment_push_deliveries', 1);
        $this->assertDatabaseHas('appointment_push_deliveries', ['state' => 'accepted']);
        [$customer, $ct] = $this->identity('09000004001', 'customer');
        $this->panel('customer', $ct)->postJson('/api/v1/operations/customer/push/unsubscribe', ['endpoint' => $destination['endpoint']])->assertNoContent();
        $this->assertSame('', DB::table('appointment_push_subscriptions')->value('destination'));
        $this->panel('customer', $ct)->postJson("$base/bookings/$booking/cancel", [])->assertOk();
        $dispatch = DB::table('appointment_reminder_dispatches')->value('id');
        $this->assertNull(app(AppointmentReminders::class)->current($dispatch, 'sms'));
        $this->assertNull(app(AppointmentReminders::class)->current($dispatch, 'push'));
        $today = now('Asia/Tehran')->startOfDay();
        foreach ([0, 6, 7, -1] as $days) {
            DB::table('bookings')->insert(['business_id' => $bid, 'customer_id' => $customer, 'service_id' => $service->id, 'date' => $today->copy()->subDays($days)->toDateString(), 'start_time' => '12:00', 'end_time' => '12:45', 'status' => 'accepted', 'created_at' => now(), 'updated_at' => now()]);
        }
        $this->getJson('/api/v1/operations/customer/bookings/recent')->assertOk()->assertJsonPath('from', $today->copy()->subDays(6)->toDateString())->assertJsonCount(2, 'items');
    }

    public function test_live_otp_adapter_contract_and_missing_role_no_implicit_registration(): void
    {
        config(['pertime.local_test_auth' => false, 'pertime.kavenegar_otp_enabled' => true, 'pertime.otp_key' => str_repeat('x', 32), 'pertime.kavenegar_api_key' => 'ExampleTestingIdentifier', 'pertime.kavenegar_otp_mode' => 'verify', 'pertime.kavenegar_template' => 'login_four']);
        Http::preventStrayRequests();
        $sentCode = null;
        Http::fake(function ($request) use (&$sentCode) {
            $this->assertSame('https://api.kavenegar.com/v1/ExampleTestingIdentifier/verify/lookup.json/', $request->url());
            $this->assertSame('09000004001', $request['receptor']);
            $this->assertSame('sms', $request['type']);
            $this->assertSame('login_four', $request['template']);
            $sentCode = $request['token'];
            $this->assertMatchesRegularExpression('/^[0-9]{4}$/D', $sentCode);

            return Http::response(['return' => ['status' => 200], 'entries' => [['messageid' => 123]]]);
        });
        $header = ['X-PerTime-Identity' => '1'];
        $challenge = $this->postJson('/api/v1/identity/otp/request', ['mobile' => '09000004001', 'role' => 'provider'], $header)->assertOk()->json();
        $this->assertArrayNotHasKey('testCode', $challenge);
        $this->postJson('/api/v1/identity/otp/verify', ['mobile' => '09000004001', 'role' => 'provider', 'challengeId' => $challenge['challengeId'], 'code' => $sentCode], $header)->assertUnauthorized();
        $id = DB::table('accounts')->where('mobile', '09000004001')->value('id');
        $this->assertDatabaseMissing('account_roles', ['account_id' => $id, 'role' => 'provider']);
        Http::assertSentCount(1);
    }

    public function test_real_standard_sms_overrides_fixture_and_preserves_cooldown(): void
    {
        config(['pertime.local_test_auth' => true, 'pertime.local_otp_resend_seconds' => 0, 'pertime.otp_resend_seconds' => 60,
            'pertime.kavenegar_otp_enabled' => true, 'pertime.otp_key' => str_repeat('x', 64), 'pertime.kavenegar_api_key' => 'ExampleTestingIdentifier',
            'pertime.kavenegar_otp_mode' => 'send', 'pertime.kavenegar_otp_sender' => '', 'pertime.kavenegar_template' => '']);
        Http::preventStrayRequests();
        $sentCode = null;
        Http::fake(function ($request) use (&$sentCode) {
            $this->assertSame('https://api.kavenegar.com/v1/ExampleTestingIdentifier/sms/send.json/', $request->url());
            $this->assertSame('09000004001', $request['receptor']);
            $this->assertArrayNotHasKey('sender', $request->data());
            $this->assertArrayNotHasKey('token', $request->data());
            $this->assertMatchesRegularExpression('/کد ورود به پرتایم: ([0-9]{4})/u', $request['message']);
            preg_match('/کد ورود به پرتایم: ([0-9]{4})/u', $request['message'], $matches);
            $sentCode = $matches[1];

            return Http::response(['return' => ['status' => 200], 'entries' => [['messageid' => 123]]]);
        });
        $header = ['X-PerTime-Identity' => '1', 'Origin' => 'http://localhost:4200'];
        $this->getJson('/api/v1/identity/access-mode')->assertOk()->assertJsonPath('testAuthentication', false);
        $body = ['mobile' => '09000004001', 'role' => 'customer'];
        $challenge = $this->postJson('/api/v1/identity/otp/request', $body, $header)->assertOk()->assertJsonPath('resendSeconds', 60)->json();
        $this->assertArrayNotHasKey('testCode', $challenge);
        $this->postJson('/api/v1/identity/otp/request', $body, $header)->assertTooManyRequests();
        $this->postJson('/api/v1/identity/otp/verify', $body + ['challengeId' => $challenge['challengeId'], 'code' => $sentCode], $header)->assertOk();
        Http::assertSentCount(1);
    }

    public function test_invalid_real_config_never_falls_back_to_fixture(): void
    {
        config(['pertime.local_test_auth' => true, 'pertime.kavenegar_otp_enabled' => true, 'pertime.otp_key' => '',
            'pertime.kavenegar_api_key' => '', 'pertime.kavenegar_otp_mode' => 'send']);
        Http::preventStrayRequests();
        $this->getJson('/api/v1/identity/access-mode')->assertOk()->assertJsonPath('testAuthentication', false);
        $this->postJson('/api/v1/identity/otp/request', ['mobile' => '09000004001', 'role' => 'customer'], ['X-PerTime-Identity' => '1'])->assertServiceUnavailable();
        Http::assertNothingSent();
    }

    public function test_fixture_challenge_is_not_valid_after_real_mode_activated(): void
    {
        config(['pertime.local_test_auth' => true, 'pertime.otp_key' => str_repeat('x', 64)]);
        $header = ['X-PerTime-Identity' => '1'];
        $body = ['mobile' => '09000004001', 'role' => 'customer'];
        $challenge = $this->postJson('/api/v1/identity/otp/request', $body, $header)->assertOk()->json();
        config(['pertime.kavenegar_otp_enabled' => true, 'pertime.kavenegar_api_key' => 'ExampleTestingIdentifier', 'pertime.kavenegar_otp_mode' => 'send', 'pertime.kavenegar_otp_sender' => '']);
        Http::preventStrayRequests();
        $this->postJson('/api/v1/identity/otp/verify', $body + ['challengeId' => $challenge['challengeId'], 'code' => $challenge['testCode']], $header)->assertUnauthorized();
        Http::assertNothingSent();
    }

    public function test_failed_transport_does_not_expose_provider_or_retry(): void
    {
        config(['pertime.local_test_auth' => false, 'pertime.kavenegar_otp_enabled' => true, 'pertime.otp_key' => str_repeat('x', 32), 'pertime.kavenegar_api_key' => 'ExampleTestingIdentifier', 'pertime.kavenegar_otp_mode' => 'verify', 'pertime.kavenegar_template' => 'login_four']);
        Http::preventStrayRequests();
        Http::fake(['https://api.kavenegar.com/*' => Http::response(['return' => ['status' => 503]], 503)]);
        $result = $this->postJson('/api/v1/identity/otp/request', ['mobile' => '09000004001', 'role' => 'customer'], ['X-PerTime-Identity' => '1'])->assertServiceUnavailable();
        $this->assertStringNotContainsString('ExampleTestingIdentifier', $result->getContent());
        $this->assertNotNull(DB::table('otp_challenges')->value('consumed_at'));
        Http::assertSentCount(1);
    }

    public function test_attempt_ceiling_and_resend_cooldown(): void
    {
        config(['pertime.otp_resend_seconds' => 60, 'pertime.local_otp_resend_seconds' => 60]);
        $header = ['X-PerTime-Identity' => '1'];
        $body = ['mobile' => '09000004001', 'role' => 'customer'];
        $otp = $this->postJson('/api/v1/identity/otp/request', $body, $header)->assertOk()->json();
        $this->postJson('/api/v1/identity/otp/request', $body, $header)->assertTooManyRequests();
        $wrong = $otp['testCode'] === '1234' ? '1235' : '1234';
        for ($i = 0; $i < 5; $i++) {
            $this->postJson('/api/v1/identity/otp/verify', $body + ['challengeId' => $otp['challengeId'], 'code' => $wrong], $header)->assertUnauthorized();
        }
        $this->postJson('/api/v1/identity/otp/verify', $body + ['challengeId' => $otp['challengeId'], 'code' => $otp['testCode']], $header)->assertUnauthorized();
        $this->assertDatabaseHas('otp_challenges', ['id' => $otp['challengeId'], 'attempts' => 5]);
    }

    public function test_phone_and_admin_throttle_buckets_are_independent(): void
    {
        config(['pertime.local_test_auth' => false]);
        $headers = ['X-PerTime-Identity' => '1'];
        for ($i = 0; $i < 30; $i++) {
            $this->postJson('/api/v1/identity/mobile-format', ['mobile' => '09000004001'], $headers)->assertNoContent();
        }
        $this->postJson('/api/v1/identity/mobile-format', ['mobile' => '09000004001'], $headers)->assertTooManyRequests();
        for ($i = 0; $i < 5; $i++) {
            $this->postJson('/api/v1/identity/admin/login', ['username' => 'unknown', 'password' => 'wrong-password'], $headers)->assertUnauthorized();
        }
        $this->postJson('/api/v1/identity/admin/login', ['username' => 'unknown', 'password' => 'wrong-password'], $headers)->assertTooManyRequests();
    }

    public function test_capacity_alert_is_one_shot_after_exact_slot_reopens(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $bid = DB::table('businesses')->where('owner_id', $owner)->value('id');
        [$first,$ct] = $this->identity('09000004001', 'customer');
        [$second,$other] = $this->identity('09000004002', 'customer');
        $service = DB::table('services')->where('business_id', $bid)->value('id');
        $date = now('Asia/Tehran')->addDays(100)->next('Monday')->toDateString();
        $base = "/api/v1/operations/customer/businesses/$bid";
        $data = ['serviceId' => $service, 'date' => $date, 'start' => '09:00', 'end' => '09:30'];
        $id = $this->panel('customer', $ct)->postJson("$base/bookings", $data)->assertOk()->json('id');
        $watch = $this->panel('customer', $other)->postJson("$base/capacity-watches", $data)->assertOk()->json('id');
        $this->postJson("$base/capacity-watches", $data)->assertOk()->assertJsonPath('id', $watch);
        $service = app(CapacityService::class);
        $this->assertSame(0, $service->generate());
        $this->panel('customer', $ct)->postJson("$base/bookings/$id/cancel")->assertOk();
        $this->assertSame(1, $service->generate());
        $this->assertSame(0, $service->generate());
        $this->assertDatabaseHas('capacity_watches', ['id' => $watch, 'active' => false]);
        $this->assertSame(1, DB::table('notifications')->where('account_id', $second)->where('kind', 'capacity_open')->count());
        $this->assertDatabaseMissing('bookings', ['business_id' => $bid, 'customer_id' => $second, 'date' => $date]);
    }

    public function test_business_registration_idempotency_and_protected_profile(): void
    {
        [$owner,$pt] = $this->identity('09000005001', 'provider');
        $this->panel('provider', $pt);
        $category = DB::table('categories')->value('id');
        $requestId = (string) Str::uuid();
        $data = ['name' => 'مرکز خدمات تازه', 'categoryId' => (string) $category, 'province' => 'تهران', 'city' => 'تهران', 'address' => 'نشانی ساختگی', 'requestId' => $requestId];
        $id = $this->postJson('/api/v1/operations/provider/businesses/profile', $data)->assertOk()->json('id');
        $this->postJson('/api/v1/operations/provider/businesses/profile', $data)->assertOk()->assertJsonPath('id', $id);
        $data['name'] = 'نام دیگر';
        $this->postJson('/api/v1/operations/provider/businesses/profile', $data)->assertConflict();
        $this->assertSame(1, DB::table('businesses')->where('name', 'مرکز خدمات تازه')->count());
        $this->getJson("/api/v1/operations/provider/businesses/$id/profile")->assertOk()->assertJsonPath('name', 'مرکز خدمات تازه');
        [$foreign,$other] = $this->identity('09000005002', 'provider');
        $this->panel('provider', $other)->getJson("/api/v1/operations/provider/businesses/$id/profile")->assertNotFound();
    }

    public function test_cross_business_customer_overlap_and_schedule_changes(): void
    {
        [$customer,$ct] = $this->identity('09000004001', 'customer');
        $this->panel('customer', $ct);
        $businesses = DB::table('relationships')->where('customer_id', $customer)->where('state', 'granted')->orderBy('business_id')->pluck('business_id')->all();
        $this->assertGreaterThan(1, count($businesses));
        [$a,$b] = $businesses;
        $date = now('Asia/Tehran')->addDays(100)->next('Monday')->toDateString();
        $pathA = "/api/v1/operations/customer/businesses/$a";
        $pathB = "/api/v1/operations/customer/businesses/$b";
        $slotsA = $this->getJson("$pathA/booking-availability?date=$date&slots=true")->assertOk()->json();
        $slotsB = $this->getJson("$pathB/booking-availability?date=$date&slots=true")->assertOk()->json();
        $pair = null;
        foreach ($slotsA as $x) {
            foreach ($slotsB as $y) {
                if ($x['start'] < $y['end'] && $x['end'] > $y['start']) {
                    $pair = [$x, $y];
                    break 2;
                }
            }
        }
        $this->assertNotNull($pair);
        $sa = DB::table('services')->where('business_id', $a)->value('id');
        $sb = DB::table('services')->where('business_id', $b)->value('id');
        $this->postJson("$pathA/bookings", ['date' => $date, 'serviceId' => $sa] + $pair[0])->assertOk();
        $this->postJson("$pathB/bookings", ['date' => $date, 'serviceId' => $sb] + $pair[1])->assertConflict();
        $owner = DB::table('businesses')->where('id', $a)->value('owner_id');
        $mobile = DB::table('accounts')->where('id', $owner)->value('mobile');
        [$_,$pt] = $this->identity($mobile, 'provider');
        $this->panel('provider', $pt);
        $schedulePath = "/api/v1/operations/provider/businesses/$a/work-schedule";
        $schedule = $this->getJson($schedulePath)->assertOk()->json();
        $schedule['holidays'][] = $date;
        $this->postJson($schedulePath, $schedule)->assertConflict();
        $schedule['holidays'] = [];
        $schedule['slotMinutes'] = 60;
        $this->postJson($schedulePath, $schedule)->assertNoContent();
    }

    public function test_seed_is_idempotent(): void
    {
        $this->assertDatabaseCount('businesses', 14);
        $this->assertDatabaseCount('accounts', 26);
        $this->seed(DevelopmentSeeder::class);
        $this->assertDatabaseCount('businesses', 14);
        $this->assertDatabaseCount('accounts', 26);
    }
}
