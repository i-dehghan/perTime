<?php

namespace Tests\Feature;

use Database\Seeders\DevelopmentSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Storage;
use Illuminate\Support\Str;
use Tests\TestCase;

final class BusinessProfileMediaTest extends TestCase
{
    use RefreshDatabase;

    protected function setUp(): void
    {
        parent::setUp();
        config(['pertime.local_test_auth' => true, 'pertime.otp_resend_seconds' => 0, 'app.key' => 'base64:'.base64_encode(random_bytes(32))]);
        Storage::fake('local');
        $this->seed(DevelopmentSeeder::class);
    }

    private function fixtureSession(string $mobile, string $role): array
    {
        $headers = ['X-PerTime-Identity' => '1', 'X-PerTime-Panel' => $role];
        $challenge = $this->postJson('/api/v1/identity/otp/request', ['mobile' => $mobile, 'role' => $role], $headers)->assertOk()->json();
        $response = $this->postJson('/api/v1/identity/otp/verify', ['mobile' => $mobile, 'role' => $role, 'challengeId' => $challenge['challengeId'], 'code' => $challenge['testCode']], $headers)->assertOk();
        $cookie = collect($response->headers->getCookies())->first(fn ($c) => $c->getName() === 'pertime_'.$role);
        $this->assertNotNull($cookie);

        return [$response->json('accountId'), $cookie->getValue()];
    }

    private function panel(string $role, string $token): self
    {
        return $this->withCredentials()->withUnencryptedCookie('pertime_'.$role, $token)->withHeaders(['X-PerTime-Panel' => $role, 'X-PerTime-Identity' => '1']);
    }

    private function png(int $color): string
    {
        $image = imagecreatetruecolor(140, 80);
        imagefill($image, 0, 0, $color);
        ob_start();
        imagepng($image);

        return ob_get_clean();
    }

    private function upload(string $path, string $token, string $bytes, string $mime = 'image/png')
    {
        return $this->call('POST', $path, [], ['pertime_provider' => $token], [], ['CONTENT_TYPE' => $mime, 'HTTP_X_PERTIME_PANEL' => 'provider', 'HTTP_X_PERTIME_IDENTITY' => '1', 'HTTP_ACCEPT' => 'application/json'], $bytes);
    }

    public function test_photo_replace_delete_and_granted_relationship_scope(): void
    {
        [$owner, $token] = $this->fixtureSession('09000005001', 'provider');
        [$other, $otherToken] = $this->fixtureSession('09000005002', 'provider');
        [$customer, $customerToken] = $this->fixtureSession('09000004001', 'customer');
        [, $nonMember] = $this->fixtureSession('09000004012', 'customer');
        $business = DB::table('businesses')->where('owner_id', $owner)->value('id');
        $otherBusiness = DB::table('businesses')->where('owner_id', $other)->value('id');
        $this->assertDatabaseHas('relationships', ['business_id' => $business, 'customer_id' => $customer, 'state' => 'granted']);
        $provider = "/api/v1/operations/provider/businesses/$business";
        $customerPath = "/api/v1/operations/customer/businesses/$business";
        $this->panel('provider', $token)->getJson("$provider/profile")->assertOk()->assertJsonPath('hasPhoto', false);
        $this->upload("$provider/photo", $otherToken, $this->png(0xFF0000))->assertNotFound();
        $this->upload("$provider/photo", $token, $this->png(0xFF0000), 'image/jpeg')->assertUnprocessable();
        $this->upload("$provider/photo", $token, 'not a photo', 'text/plain')->assertStatus(415);
        $this->upload("$provider/photo", $token, str_repeat('x', 4 * 1024 * 1024 + 1))->assertStatus(413);
        $this->upload("$provider/photo", $token, $this->png(0xFF0000))->assertNoContent();
        $old = DB::table('businesses')->where('id', $business)->value('photo_path');
        Storage::disk('local')->assertExists($old);
        $this->assertSame(IMAGETYPE_JPEG, getimagesizefromstring(Storage::disk('local')->get($old))[2]);
        $this->panel('provider', $token)->getJson("$provider/profile")->assertOk()->assertJsonPath('hasPhoto', true);
        $this->panel('customer', $customerToken)->get("$customerPath/photo")->assertOk()->assertHeader('Content-Type', 'image/jpeg')->assertHeader('Cross-Origin-Resource-Policy', 'same-origin');
        $this->panel('customer', $nonMember)->get("$customerPath/photo")->assertNotFound();
        $this->panel('customer', $customerToken)->deleteJson("$provider/photo")->assertForbidden();
        $this->panel('provider', $otherToken)->deleteJson("$provider/photo")->assertNotFound();
        $this->panel('provider', $token)->deleteJson("/api/v1/operations/provider/businesses/$otherBusiness/photo")->assertNotFound();
        $this->panel('provider', $token)->deleteJson("$provider/photo", [], ['X-PerTime-Identity' => '0'])->assertForbidden();
        $this->upload("$provider/photo", $token, $this->png(0x0000FF))->assertNoContent();
        $new = DB::table('businesses')->where('id', $business)->value('photo_path');
        $this->assertNotSame($old, $new);
        Storage::disk('local')->assertMissing($old);
        Storage::disk('local')->assertExists($new);
        $this->panel('provider', $token)->deleteJson("$provider/photo")->assertNoContent();
        $this->deleteJson("$provider/photo")->assertNoContent();
        Storage::disk('local')->assertMissing($new);
        $this->getJson("$provider/profile")->assertOk()->assertJsonPath('hasPhoto', false);
        $this->get("$provider/photo")->assertNotFound();
        $this->panel('customer', $customerToken)->get("$customerPath/photo")->assertNotFound();
        $this->getJson('/api/v1/operations/customer/businesses')->assertOk()->assertJsonFragment(['id' => (string) $business, 'hasPhoto' => false]);
    }

    public function test_optional_location_pair_is_persisted_private_and_clearable(): void
    {
        [$owner, $token] = $this->fixtureSession('09000005001', 'provider');
        [, $customerToken] = $this->fixtureSession('09000004001', 'customer');
        [, $nonMember] = $this->fixtureSession('09000004012', 'customer');
        $row = DB::table('businesses')->where('owner_id', $owner)->first();
        $url = '/api/v1/operations/provider/businesses/profile';
        $profile = ['id' => $row->id, 'name' => $row->name, 'categoryId' => $row->category_id, 'province' => $row->province, 'city' => $row->city, 'address' => $row->address];
        $this->panel('provider', $token)->postJson($url, $profile + ['latitude' => 35.689234, 'longitude' => 51.389012])->assertOk();
        $path = "/api/v1/operations/provider/businesses/{$row->id}/profile";
        $this->getJson($path)->assertOk()->assertJsonPath('latitude', 35.689234)->assertJsonPath('longitude', 51.389012);
        $this->postJson($url, $profile + ['latitude' => 35.6])->assertUnprocessable();
        $this->postJson($url, $profile + ['latitude' => 100, 'longitude' => 51])->assertUnprocessable();
        $this->postJson($url, $profile + ['latitude' => null, 'longitude' => 51])->assertUnprocessable();
        $this->postJson($url, $profile)->assertOk();
        $this->getJson($path)->assertOk()->assertJsonPath('latitude', 35.689234);
        $customer = $this->panel('customer', $customerToken)->getJson('/api/v1/operations/customer/businesses')->assertOk()->json();
        $this->assertSame(35.689234, collect($customer)->firstWhere('id', (string) $row->id)['latitude']);
        $public = $this->panel('customer', $nonMember)->getJson('/api/v1/operations/customer/explore?size=100')->assertOk()->json('items');
        $item = collect($public)->firstWhere('id', (string) $row->id);
        $this->assertFalse($item['isMember']);
        $this->assertArrayNotHasKey('latitude', $item);
        $this->assertArrayNotHasKey('longitude', $item);
        $this->panel('provider', $token)->postJson($url, $profile + ['latitude' => null, 'longitude' => null])->assertOk();
        $this->getJson($path)->assertOk()->assertJsonPath('latitude', null)->assertJsonPath('longitude', null);
        // Location participates in the existing creation idempotency digest.
        unset($profile['id']);
        $profile['requestId'] = (string) Str::uuid();
        $create = $profile + ['latitude' => 32.65, 'longitude' => 51.66];
        $created = $this->postJson($url, $create)->assertOk()->json('id');
        $this->postJson($url, $create)->assertOk()->assertJsonPath('id', $created);
        $this->postJson($url, array_replace($create, ['latitude' => 35.6]))->assertConflict();
    }
}
