<?php

namespace Tests\Feature;

use App\Modules\Notifications\BookingRevision;
use Database\Seeders\DevelopmentSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\DB;
use Tests\TestCase;

final class BookingRevisionTest extends TestCase
{
    use RefreshDatabase;

    protected function setUp(): void
    {
        parent::setUp();
        config(['pertime.local_test_auth' => true, 'pertime.otp_resend_seconds' => 0, 'app.key' => 'base64:'.base64_encode(random_bytes(32))]);
        $this->seed(DevelopmentSeeder::class);
    }

    private function authenticate(string $mobile, string $role): array
    {
        $headers = ['X-PerTime-Identity' => '1', 'X-PerTime-Panel' => $role];
        $challenge = $this->postJson('/api/v1/identity/otp/request', compact('mobile', 'role'), $headers)->assertOk()->json();
        $response = $this->postJson('/api/v1/identity/otp/verify', [
            'mobile' => $mobile, 'role' => $role, 'challengeId' => $challenge['challengeId'], 'code' => $challenge['testCode'],
        ], $headers)->assertOk();
        $cookie = collect($response->headers->getCookies())->first(fn ($cookie) => $cookie->getName() === 'pertime_'.$role);

        return [(int) $response->json('accountId'), $cookie->getValue()];
    }

    public function test_content_free_revisions_are_actor_role_scoped_transactional_and_revocable(): void
    {
        [$customer, $ct] = $this->authenticate('09000004001', 'customer');
        [$provider, $pt] = $this->authenticate('09000005001', 'provider');
        [$outsider, $ot] = $this->authenticate('09000004012', 'customer');
        DB::beginTransaction();
        BookingRevision::changed($customer, $provider);
        DB::rollBack();
        $this->assertSame('0', BookingRevision::current($customer, 'customer'));
        DB::transaction(fn () => BookingRevision::changed($customer, $provider));
        $this->assertSame('1', BookingRevision::current($customer, 'customer'));
        $this->assertSame('1', BookingRevision::current($provider, 'provider'));
        $this->assertSame('0', BookingRevision::current($outsider, 'customer'));

        $this->flushHeaders();
        $this->getJson('/api/v1/realtime/customer/revision')->assertUnauthorized();
        $this->withCredentials()->withUnencryptedCookie('pertime_customer', $ct)->getJson('/api/v1/realtime/customer/revision?accountId='.$outsider)
            ->assertOk()->assertExactJson(['revision' => '1']);
        $this->withHeader('Origin', 'https://foreign.example.invalid')->getJson('/api/v1/realtime/customer/revision')->assertForbidden();
        $this->flushHeaders();
        $this->getJson('/api/v1/realtime/provider/revision')->assertUnauthorized();
        $this->withCredentials()->withUnencryptedCookie('pertime_provider', $pt)->getJson('/api/v1/realtime/provider/revision')
            ->assertOk()->assertExactJson(['revision' => '1']);
        $this->withHeader('X-PerTime-Panel', 'customer')->getJson('/api/v1/realtime/provider/revision')->assertForbidden();
        $this->flushHeaders();
        $this->withCredentials()->withUnencryptedCookie('pertime_customer', $ot)->getJson('/api/v1/realtime/customer/revision')
            ->assertOk()->assertExactJson(['revision' => '0']);
        DB::table('panel_sessions')->where('digest', hash('sha256', $pt))->update(['revoked_at' => now()]);
        $this->getJson('/api/v1/realtime/provider/revision')->assertUnauthorized();
    }
}
