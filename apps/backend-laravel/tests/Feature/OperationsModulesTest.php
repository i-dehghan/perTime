<?php

namespace Tests\Feature;

use Database\Seeders\DevelopmentSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Hash;
use Illuminate\Support\Str;
use Tests\TestCase;

final class OperationsModulesTest extends TestCase
{
    use RefreshDatabase;

    private int $owner;

    private int $customer;

    private int $business;

    private int $service;

    protected function setUp(): void
    {
        parent::setUp();
        config(['pertime.local_test_auth' => true, 'pertime.otp_resend_seconds' => 0, 'app.key' => 'base64:'.base64_encode(random_bytes(32))]);
        $this->seed(DevelopmentSeeder::class);
        $this->owner = DB::table('accounts')->where('mobile', '09000005001')->value('id');
        $this->customer = DB::table('accounts')->where('mobile', '09000004001')->value('id');
        $this->business = DB::table('businesses')->where('owner_id', $this->owner)->value('id');
        $this->service = DB::table('services')->where('business_id', $this->business)->value('id');
    }

    private function login(string $role, string $mobile = ''): void
    {
        $h = ['X-PerTime-Identity' => '1', 'X-PerTime-Panel' => $role];
        if ($role === 'admin') {
            if (! DB::table('accounts')->where('username', 'test-admin')->exists()) {
                $id = DB::table('accounts')->insertGetId(['username' => 'test-admin', 'password' => Hash::make('only-a-test-password'), 'display_name' => 'Test Administrator', 'created_at' => now(), 'updated_at' => now()]);
                DB::table('account_roles')->insert(['account_id' => $id, 'role' => 'admin']);
            }
            $response = $this->postJson('/api/v1/identity/admin/login', ['username' => 'test-admin', 'password' => 'only-a-test-password'], $h)->assertOk();
        } else {
            $otp = $this->postJson('/api/v1/identity/otp/request', ['mobile' => $mobile, 'role' => $role], $h)->assertOk()->json();
            $response = $this->postJson('/api/v1/identity/otp/verify', ['mobile' => $mobile, 'role' => $role, 'challengeId' => $otp['challengeId'], 'code' => $otp['testCode']], $h)->assertOk();
        }
        $cookie = collect($response->headers->getCookies())->first(fn ($c) => $c->getName() === 'pertime_'.$role);
        $this->assertNotNull($cookie);
        $this->withCredentials()->withUnencryptedCookie('pertime_'.$role, $cookie->getValue())->withHeaders(['X-PerTime-Panel' => $role, 'X-PerTime-Identity' => '1']);
    }

    private function op(string $path): string
    {
        return '/api/v1/operations/'.$path;
    }

    public function test_admin_service_recurrence_parity_preserves_history_and_scope(): void
    {
        $id = $this->service;
        $path = $this->op('admin/services/'.$id);
        $before = DB::table('services')->where('id', $id)->first();
        $revision = ['name' => $before->name, 'intervalDays' => 3, 'recurrenceUnit' => 'month'];
        $this->login('provider', '09000005001');
        $this->postJson($path, $revision)->assertForbidden();
        $this->login('admin');
        $this->postJson($path, $revision)->assertOk()->assertJsonPath('id', (string) $id);
        $after = DB::table('services')->where('id', $id)->first();
        $this->assertSame('month', $after->recurrence_unit);
        $this->assertSame(3, (int) $after->recurrence_days);
        foreach (['business_id', 'category_id', 'active', 'duration_minutes'] as $field) {
            $this->assertSame($before->$field, $after->$field);
        }
        $this->getJson($this->op('admin/services'))->assertOk()->assertJsonFragment(['id' => (string) $id, 'recurrenceUnit' => 'month', 'editable' => true]);
        $this->postJson($path, ['name' => $before->name, 'intervalDays' => 121, 'recurrenceUnit' => 'month'])->assertUnprocessable();
        $this->postJson($path, ['name' => $before->name, 'intervalDays' => 4])->assertUnprocessable();
        DB::table('bookings')->insert(['business_id' => $this->business, 'customer_id' => $this->customer, 'service_id' => $id,
            'date' => now('Asia/Tehran')->subDays(30)->toDateString(), 'start_time' => '09:00', 'end_time' => '10:00', 'status' => 'cancelled', 'created_at' => now(), 'updated_at' => now()]);
        $this->postJson($path, array_replace($revision, ['name' => 'نام متفاوت آزمایشی']))->assertConflict();
        $this->assertSame($before->name, DB::table('services')->where('id', $id)->value('name'));
        DB::table('services')->where('id', $id)->update(['active' => false]);
        $this->postJson($path, $revision)->assertConflict();
        $this->postJson($this->op('admin/services/999999'), $revision)->assertNotFound();
    }

    public function test_admin_catalog_visit_field_snapshots_and_recurring_reminders(): void
    {
        $this->login('admin');
        $cat = DB::table('businesses')->where('id', $this->business)->value('category_id');
        $this->getJson($this->op('admin/summary'))->assertOk();
        $this->postJson($this->op('admin/reminder-default'), ['days' => 5])->assertNoContent();
        foreach (['users', 'services', 'visits', 'bookings', 'notifications', 'businesses'] as $kind) {
            $this->getJson($this->op('admin/'.$kind))->assertOk();
        }
        $field = $this->postJson($this->op('admin/fields'), ['categoryId' => $cat, 'label' => 'کارکرد خودرو', 'type' => 'number', 'required' => true])->assertOk()->json('id');
        $this->login('provider', '09000005001');
        $path = $this->op('provider/businesses/'.$this->business.'/visits');
        $visit = ['customerId' => $this->customer, 'serviceId' => $this->service, 'visitedOn' => now('Asia/Tehran')->subDays(100)->toDateString(), 'requestId' => (string) Str::uuid()];
        $this->postJson($path, $visit)->assertUnprocessable();
        $visit['customFields'] = [['id' => $field, 'value' => '125000']];
        $visit['providerDue'] = now('Asia/Tehran')->addDays(1)->toDateString();
        $id = $this->postJson($path, $visit)->assertCreated()->json('id');
        $this->postJson($path, $visit)->assertCreated()->assertJsonPath('id', $id);
        $this->getJson($path)->assertOk();
        $this->postJson($path, array_replace($visit, ['requestId' => (string) Str::uuid(), 'customerId' => 999999]))->assertNotFound();
        $this->login('customer', '09000004001');
        $base = $this->op('customer/businesses/'.$this->business);
        $this->getJson($base.'/visit-history')->assertOk();
        $this->getJson($base.'/recurring')->assertOk()->assertJsonPath('0.leadDays', 5);
        $this->postJson($base.'/preferences', ['weekdays' => 127, 'enabled' => true, 'leadDays' => 3])->assertNoContent();
        $this->postJson($base.'/visits/'.$id.'/due-date', ['overrideDate' => now('Asia/Tehran')->addDay()->toDateString()])->assertNoContent();
        $this->artisan('pertime:reminders')->assertSuccessful();
        $count = DB::table('reminder_dispatches')->count();
        $this->assertGreaterThan(0, $count);
        $this->artisan('pertime:reminders')->assertSuccessful();
        $this->assertDatabaseCount('reminder_dispatches', $count);
        $this->getJson($this->op('customer/notifications'))->assertOk();
    }

    public function test_activity_transition_preserves_original_catalog_history_and_existing_bookings(): void
    {
        $bid = $this->business;
        $business = DB::table('businesses')->find($bid);
        $old = (int) $business->category_id;
        $new = (int) DB::table('categories')->where('id', '<>', $old)->value('id');
        $service = DB::table('services')->find($this->service);
        $provider = $this->op("provider/businesses/$bid");
        $customer = $this->op("customer/businesses/$bid");
        $other = DB::table('businesses')->where('owner_id', '<>', $this->owner)->value('id');
        $this->login('provider', '09000005001');
        $this->getJson("$provider/service-catalog")->assertOk()->assertJsonPath('0.categoryId', (string) $old);
        $this->postJson("$provider/category", ['categoryId' => $new])->assertConflict();
        $profile = ['id' => $bid, 'name' => $business->name, 'categoryId' => $new, 'province' => $business->province, 'city' => $business->city, 'address' => $business->address];
        $this->postJson($this->op('provider/businesses/profile'), $profile)->assertConflict();
        $this->postJson($this->op("provider/businesses/$other/category"), ['categoryId' => $new])->assertNotFound();
        $this->getJson($this->op("provider/categories/$new/fields"))->assertNotFound();
        $field = $this->postJson("$provider/services/{$service->id}/fields", ['label' => 'آزمون سابقه فعالیت', 'type' => 'text'])->assertOk()->json('id');
        $visitInput = ['customerId' => $this->customer, 'serviceId' => $service->id, 'visitedOn' => now('Asia/Tehran')->subDays(20)->toDateString(), 'customFields' => [['id' => $field, 'value' => 'مقدار سابقه']], 'requestId' => (string) Str::uuid()];
        $visit = $this->postJson("$provider/visits", $visitInput)->assertCreated()->json('id');
        $savedVisit = (array) DB::table('visits')->find($visit);
        $this->login('customer', '09000004001');
        $day = now('Asia/Tehran')->addDays(50)->next('Monday')->toDateString();
        $slot = $this->getJson("$customer/booking-availability?date=$day&serviceId={$service->id}")->assertOk()->json('0');
        $input = ['serviceId' => $service->id, 'date' => $day] + $slot;
        $booking = $this->postJson("$customer/bookings", $input)->assertOk()->json('id');
        $this->login('admin');
        $this->postJson($this->op("admin/businesses/$bid"), $profile)->assertConflict();
        $this->login('provider', '09000005001');
        $this->postJson("$provider/services/{$service->id}", ['name' => 'عنوان جدید سابقه‌دار', 'intervalDays' => 30])->assertConflict();
        foreach (DB::table('services')->where('business_id', $bid)->pluck('id') as $sid) {
            $this->postJson("$provider/services/$sid/active", ['isActive' => false])->assertNoContent();
        }
        $this->postJson("$provider/category", ['categoryId' => $new])->assertNoContent();
        $this->assertDatabaseHas('businesses', ['id' => $bid, 'category_id' => $new]);
        $this->assertDatabaseHas('services', ['id' => $service->id, 'category_id' => $old, 'active' => false, 'name' => $service->name]);
        $this->getJson("$provider/services")->assertOk()->assertExactJson([]);
        $this->postJson("$provider/services/{$service->id}/active", ['isActive' => true])->assertConflict();
        $this->postJson("$provider/services/{$service->id}", ['name' => $service->name, 'intervalDays' => 30, 'categoryId' => $new])->assertConflict();
        $this->postJson("$provider/services/{$service->id}/fields/$field", ['label' => 'تغییر غیرمجاز', 'type' => 'text'])->assertConflict();
        $this->getJson("$provider/services/{$service->id}/fields")->assertOk()->assertJsonFragment(['categoryId' => (string) $old, 'id' => (string) $field]);
        $this->postJson("$provider/services", ['name' => $service->name, 'intervalDays' => 5, 'categoryId' => $old])->assertUnprocessable();
        $replacement = $this->postJson("$provider/services", ['name' => $service->name, 'intervalDays' => 5, 'categoryId' => $new])->assertOk()->json('id');
        $this->assertNotSame((string) $service->id, $replacement);
        $this->assertDatabaseHas('services', ['id' => $replacement, 'category_id' => $new]);
        $this->postJson("$provider/services", ['name' => $service->name, 'intervalDays' => 5, 'categoryId' => $new])->assertConflict();
        $this->postJson("$provider/visits", $visitInput)->assertCreated()->assertJsonPath('id', $visit);
        $this->postJson("$provider/visits", array_replace($visitInput, ['requestId' => (string) Str::uuid()]))->assertNotFound();
        $this->assertSame($savedVisit, (array) DB::table('visits')->find($visit));
        $this->getJson("$provider/visits")->assertOk()->assertJsonFragment(['id' => $visit, 'categoryId' => (string) $old]);
        // Existing pending reservation can be accepted even though the old service is retired.
        $this->postJson("$provider/bookings/$booking/status", ['status' => 'accepted'])->assertOk();
        $this->login('customer', '09000004001');
        $options = $this->getJson("$customer/booking-options")->assertOk()->json('services');
        $this->assertSame([$replacement], array_column($options, 'id'));
        $this->getJson("$customer/booking-availability?date=$day&serviceId={$service->id}")->assertNotFound();
        $this->postJson("$customer/bookings", $input)->assertNotFound();
        $this->postJson("$customer/capacity-watches", $input)->assertNotFound();
        $this->postJson("$customer/bookings/$booking/reschedule", $input)->assertConflict();
        // The new service cannot reuse an occupied old-service appointment interval.
        $this->postJson("$customer/bookings", array_replace($input, ['serviceId' => $replacement]))->assertConflict();
        $this->getJson("$customer/bookings")->assertOk()->assertJsonFragment(['id' => $booking, 'status' => 'accepted', 'serviceOffered' => false, 'categoryId' => (string) $old]);
        $this->postJson("$customer/bookings/$booking/cancel", [])->assertOk();
        $this->getJson("$customer/visit-history")->assertOk()->assertJsonFragment(['id' => $visit, 'categoryId' => (string) $old]);
        $this->assertNotContains($visit, array_column($this->getJson("$customer/recurring")->assertOk()->json(), 'visitId'));
        $this->login('provider', '09000005001');
        $this->postJson("$provider/services/$replacement/active", ['isActive' => false])->assertNoContent();
        // Admin can switch activities once all incompatible services have been retired.
        $this->login('admin');
        $this->postJson($this->op("admin/businesses/$bid"), array_replace($profile, ['categoryId' => $old]))->assertOk();
        $this->login('provider', '09000005001');
        $this->postJson("$provider/services/{$service->id}/active", ['isActive' => true])->assertNoContent();
        $this->getJson("$provider/services")->assertOk()->assertJsonCount(1)->assertJsonPath('0.id', (string) $service->id);
        $this->assertDatabaseHas('services', ['id' => $replacement, 'category_id' => $new, 'active' => false]);
        $this->assertDatabaseHas('bookings', ['id' => $booking, 'service_id' => $service->id, 'status' => 'cancelled']);
        $this->assertSame($savedVisit, (array) DB::table('visits')->find($visit));
    }

    public function test_support_is_central_and_private(): void
    {
        $this->login('customer', '09000004001');
        $input = ['subject' => 'راهنمای رزرو', 'body' => 'برای نوبت نیاز به راهنمایی دارم', 'requestId' => (string) Str::uuid()];
        $id = $this->postJson($this->op('customer/support'), $input)->assertOk()->json('id');
        $this->postJson($this->op('customer/support'), $input)->assertOk()->assertJsonPath('id', $id);
        $this->login('provider', '09000005001');
        $this->getJson($this->op('provider/support/'.$id))->assertNotFound();
        $this->login('admin');
        $this->getJson($this->op('admin/support/'.$id))->assertOk()->assertJsonPath('ticket.subject', $input['subject']);
        $this->postJson($this->op('admin/support/'.$id.'/messages'), ['body' => 'پاسخ راهنما', 'requestId' => (string) Str::uuid()])->assertOk();
        $this->assertDatabaseHas('notifications', ['account_id' => $this->customer, 'kind' => 'support_reply']);
        $this->postJson($this->op('admin/support/'.$id.'/status'), ['state' => 'resolved'])->assertNoContent();
        $this->postJson($this->op('admin/support/'.$id.'/messages'), ['body' => 'بسته است', 'requestId' => (string) Str::uuid()])->assertConflict();
    }

    public function test_wallet_settlement_is_verified_once_and_subscription_price_snapshotted(): void
    {
        $this->login('admin');
        $plan = $this->postJson($this->op('admin/plans'), ['name' => 'پلن آزمون', 'durationDays' => 30, 'priceRial' => '150000', 'isActive' => true])->assertOk()->json('id');
        $this->postJson($this->op('admin/sms-tariff'), ['amountRial' => '500'])->assertOk();
        $this->login('provider', '09000005001');
        $base = $this->op('provider/businesses/'.$this->business);
        $data = ['purpose' => 'wallet', 'amountRial' => '200000', 'requestId' => (string) Str::uuid()];
        $intent = $this->postJson($base.'/payment-checkout', $data)->assertOk()->json('intentId');
        $this->postJson($base.'/payment-checkout', $data)->assertOk()->assertJsonPath('intentId', $intent);
        $this->getJson($base.'/sms-wallet')->assertOk()->assertJsonPath('balanceRial', '0');
        $decision = $this->op('provider/payment-checkout/'.$intent.'/decision');
        $this->postJson($decision, ['decision' => 'paid'])->assertOk()->assertJsonPath('state', 'settled');
        $this->postJson($decision, ['decision' => 'paid'])->assertOk();
        $this->postJson($decision, ['decision' => 'failed'])->assertConflict();
        $this->getJson($base.'/sms-wallet')->assertOk()->assertJsonPath('balanceRial', '200000');
        $this->assertDatabaseCount('wallet_entries', 1);
        $sub = $this->postJson($base.'/payment-checkout', ['purpose' => 'subscription', 'planId' => $plan, 'requestId' => (string) Str::uuid()])->assertOk()->json('intentId');
        $this->postJson($this->op('provider/payment-checkout/'.$sub.'/decision'), ['decision' => 'paid'])->assertOk();
        $this->getJson($base.'/subscriptions')->assertOk()->assertJsonPath('0.priceRial', 150000);
        config(['pertime.local_test_auth' => false]);
        $this->postJson($base.'/payment-checkout', array_replace($data, ['requestId' => (string) Str::uuid()]))->assertServiceUnavailable();
        $this->getJson($base.'/sms-wallet')->assertOk()->assertJsonPath('balanceRial', '0');
    }
}
