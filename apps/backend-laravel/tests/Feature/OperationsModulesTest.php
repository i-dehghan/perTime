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
            $id = DB::table('accounts')->insertGetId(['username' => 'test-admin', 'password' => Hash::make('only-a-test-password'), 'display_name' => 'Test Administrator', 'created_at' => now(), 'updated_at' => now()]);
            DB::table('account_roles')->insert(['account_id' => $id, 'role' => 'admin']);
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
