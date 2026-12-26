<?php

namespace App\Modules\Catalog;

use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Storage;
use Illuminate\Validation\Rule;

final class CatalogController
{
    public function __construct(private CatalogService $service) {}

    public function businesses(Request $r)
    {
        return $this->service->list($r);
    }

    public function explore(Request $r)
    {
        $r->merge(['afterMember' => $r->has('afterMember') ? filter_var($r->query('afterMember'), FILTER_VALIDATE_BOOLEAN, FILTER_NULL_ON_FAILURE) : null, 'savedOnly' => filter_var($r->query('savedOnly', false), FILTER_VALIDATE_BOOLEAN, FILTER_NULL_ON_FAILURE)]);

        return $this->service->explore($r, $r->validate(['size' => 'nullable|integer|between:1,100', 'query' => 'nullable|string|max:100', 'category' => 'nullable|integer|min:1', 'afterId' => 'nullable|required_with:afterMember|integer|min:1', 'afterMember' => 'nullable|required_with:afterId|boolean', 'savedOnly' => 'nullable|boolean']));
    }

    public function saved(Request $r, int $businessId)
    {
        $data = $r->validate(['saved' => 'required|boolean']);
        Actor::business($r, $businessId);
        DB::table('relationships')->where('business_id', $businessId)->where('customer_id', Actor::id($r))->where('state', 'granted')->update(['is_saved' => $data['saved'], 'updated_at' => now()]);

        return response()->noContent();
    }

    public function categories(Request $r)
    {
        return DB::table('categories')->where('active', true)->orderBy('name')->get()->map(fn ($c) => ['id' => (string) $c->id, 'name' => $c->name, 'parentId' => $c->parent_id ? (string) $c->parent_id : null, 'defaultIntervalDays' => $c->default_interval_days ?? null]);
    }

    public function profile(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);
        $b = DB::table('businesses as b')->join('categories as c', 'c.id', '=', 'b.category_id')->leftJoin('categories as p', 'p.id', '=', 'c.parent_id')->where('b.id', $businessId)->where('b.owner_id', Actor::id($r))->where('b.active', true)->select('b.*', 'c.name as category_name', 'c.parent_id', 'p.name as main_category_name')->first() ?? abort(404);

        return $this->service->summary($b, true);
    }

    public function saveProfile(Request $r)
    {
        $data = $r->validate(['id' => 'nullable|integer|min:1', 'name' => 'required|string|max:150', 'categoryId' => 'required|integer|exists:categories,id', 'province' => 'required|string|max:80', 'city' => 'required|string|max:80', 'address' => 'nullable|string|max:500', 'requestId' => 'nullable|uuid']);
        abort_unless(DB::table('categories')->where('id', $data['categoryId'])->where('active', true)->exists(), 422);
        $values = ['name' => $data['name'], 'category_id' => (int) $data['categoryId'], 'province' => $data['province'], 'city' => $data['city'], 'address' => $data['address'] ?? '', 'updated_at' => now()];
        $id = DB::transaction(function () use ($r, $data, $values) {
            if ($id = $data['id'] ?? null) {
                Actor::business($r, $id, true);
                DB::table('businesses')->where('id', $id)->update($values);

                return $id;
            }
            $actor = Actor::id($r);
            abort_unless(DB::table('accounts')->where('id', $actor)->where('active', true)->lockForUpdate()->first(), 404);
            $key = $data['requestId'] ?? null;
            $digest = hash('sha256', json_encode(array_intersect_key($values, array_flip(['name', 'category_id', 'province', 'city', 'address'])), JSON_THROW_ON_ERROR));
            if ($key) {
                $existing = DB::table('business_creation_requests')->where('owner_id', $actor)->where('request_id', $key)->first();
                if ($existing) {
                    abort_unless(hash_equals($existing->payload_digest, $digest), 409);

                    return $existing->business_id;
                }
            }
            $id = DB::table('businesses')->insertGetId($values + ['owner_id' => $actor, 'created_at' => now()]);
            if ($key) {
                DB::table('business_creation_requests')->insert(['owner_id' => $actor, 'request_id' => $key, 'business_id' => $id, 'payload_digest' => $digest, 'created_at' => now()]);
            }

            return $id;
        }, 3);

        return ['id' => (string) $id];
    }

    public function category(Request $r, int $businessId)
    {
        $data = $r->validate(['categoryId' => 'required|integer|exists:categories,id']);
        Actor::business($r, $businessId);
        abort_unless(DB::table('categories')->where('id', $data['categoryId'])->where('active', true)->exists(), 422);
        // Existing services and historical records retain original category semantics: do not reclassify active catalog.
        DB::transaction(function () use ($r, $businessId, $data) {
            $b = Actor::business($r, $businessId, true);
            abort_if((int) $b->category_id !== (int) $data['categoryId'] && DB::table('services')->where('business_id', $businessId)->exists(), 409, 'Remove or migrate the existing service catalog first.');
            DB::table('businesses')->where('id', $businessId)->update(['category_id' => $data['categoryId'], 'updated_at' => now()]);
        }, 3);

        return response()->noContent();
    }

    public function services(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);

        return $this->service->services($businessId, true);
    }

    public function serviceCatalog(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);

        return $this->service->services($businessId, false);
    }

    public function saveService(Request $r, int $businessId, ?int $serviceId = null)
    {
        $business = Actor::business($r, $businessId);
        $data = $r->validate(['name' => ['required', 'string', 'max:150', Rule::unique('services', 'name')->where('business_id', $businessId)->ignore($serviceId)], 'intervalDays' => 'required|integer|between:1,3650', 'categoryId' => 'nullable|integer']);
        abort_if(isset($data['categoryId']) && (int) $data['categoryId'] !== (int) $business->category_id, 422);
        $values = ['name' => $data['name'], 'recurrence_days' => $data['intervalDays'], 'updated_at' => now()];
        if ($serviceId) {
            abort_unless(DB::table('services')->where('business_id', $businessId)->where('id', $serviceId)->update($values), 404);
        } else {
            $serviceId = DB::table('services')->insertGetId($values + ['business_id' => $businessId, 'created_at' => now()]);
        }

        return ['id' => (string) $serviceId];
    }

    public function serviceActive(Request $r, int $businessId, int $serviceId)
    {
        Actor::business($r, $businessId);
        $data = $r->validate(['active' => 'required_without:isActive|boolean', 'isActive' => 'required_without:active|boolean']);
        abort_unless(DB::table('services')->where('business_id', $businessId)->where('id', $serviceId)->update(['active' => $data['active'] ?? $data['isActive'], 'updated_at' => now()]), 404);

        return response()->noContent();
    }

    public function customers(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);
        $size = max(1, min(100, (int) $r->query('size', 100)));
        $page = max(1, (int) $r->query('page', 1));

        return DB::table('relationships as r')->join('accounts as a', 'a.id', '=', 'r.customer_id')->where('r.business_id', $businessId)->where('r.state', 'granted')->where('a.active', true)->orderBy('a.id')->forPage($page, $size)->get(['a.id', 'a.display_name', 'a.mobile'])->map(fn ($a) => ['id' => (string) $a->id, 'displayName' => $a->display_name, 'mobile' => $a->mobile]);
    }

    public function photo(Request $r, int $businessId)
    {
        $b = Actor::business($r, $businessId);
        abort_unless($b->photo_path && Storage::disk('local')->exists($b->photo_path), 404);

        return Storage::disk('local')->response($b->photo_path, null, ['Cache-Control' => 'no-store']);
    }

    public function uploadPhoto(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);
        $bytes = $r->getContent();
        abort_if(strlen($bytes) > 2 * 1024 * 1024, 413);
        $meta = @getimagesizefromstring($bytes);
        abort_unless($meta && in_array($meta[2], [IMAGETYPE_JPEG, IMAGETYPE_PNG, IMAGETYPE_WEBP], true) && $meta[0] <= 2048 && $meta[1] <= 2048, 422);
        $image = @imagecreatefromstring($bytes);
        abort_unless($image, 422);
        // Re-encode rather than retaining untrusted metadata or file names.
        ob_start();
        imagejpeg($image, null, 85);
        $safe = ob_get_clean();
        imagedestroy($image);
        $path = 'business-photos/'.bin2hex(random_bytes(16)).'.jpg';
        abort_unless(Storage::disk('local')->put($path, $safe), 503);
        $old = DB::transaction(function () use ($r, $businessId, $path) {
            $b = Actor::business($r, $businessId, true);
            DB::table('businesses')->where('id', $businessId)->update(['photo_path' => $path]);

            return $b->photo_path;
        });
        if ($old) {
            Storage::disk('local')->delete($old);
        }

        return response()->noContent();
    }
}
