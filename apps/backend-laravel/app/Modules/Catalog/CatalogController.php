<?php

namespace App\Modules\Catalog;

use App\Modules\Visits\Domain\ServiceRecurrence;
use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Storage;

final class CatalogController
{
    public function __construct(private CatalogService $service, private BusinessPhotoService $photos) {}

    public function businesses(Request $r)
    {
        return $this->service->list($r);
    }

    public function explore(Request $r)
    {
        $r->merge(['afterMember' => $r->has('afterMember') ? filter_var($r->query('afterMember'), FILTER_VALIDATE_BOOLEAN, FILTER_NULL_ON_FAILURE) : null, 'savedOnly' => filter_var($r->query('savedOnly', false), FILTER_VALIDATE_BOOLEAN, FILTER_NULL_ON_FAILURE)]);

        return $this->service->explore($r, $r->validate(['size' => 'nullable|integer|between:1,100', 'query' => 'nullable|string|max:100', 'category' => 'nullable|integer|min:1', 'afterId' => 'nullable|required_with:afterMember|integer|min:1', 'afterMember' => 'nullable|required_with:afterId|boolean', 'savedOnly' => 'nullable|boolean']));
    }

    public function publicProfile(Request $r, int $businessId)
    {
        return $this->service->publicProfile($r, $businessId);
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
        $data = $r->validate(['id' => 'nullable|integer|min:1', 'name' => 'required|string|max:150', 'categoryId' => 'required|integer|exists:categories,id', 'province' => 'required|string|max:80', 'city' => 'required|string|max:80', 'address' => 'nullable|string|max:500', 'latitude' => 'nullable|numeric|between:-90,90', 'longitude' => 'nullable|numeric|between:-180,180', 'requestId' => 'nullable|uuid']);
        abort_unless(DB::table('categories')->where('id', $data['categoryId'])->where('active', true)->exists(), 422);
        $values = ['name' => $data['name'], 'category_id' => (int) $data['categoryId'], 'province' => $data['province'], 'city' => $data['city'], 'address' => $data['address'] ?? '', 'updated_at' => now()];
        // An omitted coordinate pair preserves an existing location for older clients.
        // Explicit null/null clears it; a partial pair must never become persisted.
        $hasLatitude = array_key_exists('latitude', $data);
        $hasLongitude = array_key_exists('longitude', $data);
        abort_if($hasLatitude !== $hasLongitude || (($data['latitude'] ?? null) === null) !== (($data['longitude'] ?? null) === null), 422);
        if ($hasLatitude) {
            $values += [
                'latitude' => $data['latitude'] === null ? null : round((float) $data['latitude'], 6),
                'longitude' => $data['longitude'] === null ? null : round((float) $data['longitude'], 6),
            ];
        }
        $id = DB::transaction(function () use ($r, $data, $values) {
            if ($id = $data['id'] ?? null) {
                $business = Actor::business($r, $id, true);
                ActivityCatalog::checkTransition($business, (int) $values['category_id']);
                DB::table('businesses')->where('id', $id)->update($values);

                return $id;
            }
            $actor = Actor::id($r);
            abort_unless(DB::table('accounts')->where('id', $actor)->where('active', true)->lockForUpdate()->first(), 404);
            $key = $data['requestId'] ?? null;
            $payload = array_intersect_key($values, array_flip(['name', 'category_id', 'province', 'city', 'address']));
            // Legacy requests without a location keep their original idempotency digest.
            if (($values['latitude'] ?? null) !== null) {
                $payload += ['latitude' => $values['latitude'], 'longitude' => $values['longitude']];
            }
            $digest = hash('sha256', json_encode($payload, JSON_THROW_ON_ERROR));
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
            ActivityCatalog::checkTransition($b, (int) $data['categoryId']);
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
        Actor::business($r, $businessId);
        $data = $r->validate(['name' => 'required|string|max:120', 'intervalDays' => 'required|integer|between:1,3650', 'recurrenceUnit' => 'sometimes|in:hour,day,month,year', 'durationMinutes' => 'sometimes|nullable|integer|between:0,240', 'categoryId' => 'nullable|integer']);

        return DB::transaction(function () use ($r, $businessId, $serviceId, $data) {
            $business = Actor::business($r, $businessId, true);
            $activity = (int) $business->category_id;
            abort_if(isset($data['categoryId']) && (int) $data['categoryId'] !== $activity, 422);
            abort_unless(DB::table('categories')->where('id', $activity)->where('active', true)->exists(), 409);
            $previous = $serviceId ? DB::table('services')->where('business_id', $businessId)->where('id', $serviceId)->lockForUpdate()->first() ?? abort(404) : null;
            abort_if($previous && ! ActivityCatalog::canOffer($business, $previous), 409, 'The service is not offered in the current activity.');
            $name = trim($data['name']);
            abort_if($name === '', 422);
            abort_if($previous && $name !== $previous->name && DB::table('bookings')->where('business_id', $businessId)->where('service_id', $serviceId)->exists(), 409, 'Booking history prevents renaming the service.');
            abort_if(DB::table('services')->where(['business_id' => $businessId, 'category_id' => $activity, 'name' => $name])->when($serviceId, fn ($q) => $q->where('id', '<>', $serviceId))->exists(), 409, 'Duplicate service name in this activity.');
            abort_if($previous && ! isset($data['recurrenceUnit']) && $previous->recurrence_unit !== 'day' && (int) $previous->recurrence_days !== (int) $data['intervalDays'], 422);
            $unit = $data['recurrenceUnit'] ?? $previous?->recurrence_unit ?? 'day';
            abort_unless(ServiceRecurrence::valid((int) $data['intervalDays'], $unit), 422);
            $duration = array_key_exists('durationMinutes', $data) ? ($data['durationMinutes'] ?: null) : $previous?->duration_minutes;
            abort_if($duration !== null && $duration < 5, 422);
            $values = ['name' => $name, 'recurrence_days' => $data['intervalDays'], 'recurrence_unit' => $unit, 'duration_minutes' => $duration, 'updated_at' => now()];
            if ($serviceId) {
                DB::table('services')->where('business_id', $businessId)->where('id', $serviceId)->update($values);
            } else {
                $serviceId = DB::table('services')->insertGetId($values + ['business_id' => $businessId, 'category_id' => $activity, 'created_at' => now()]);
            }

            return ['id' => (string) $serviceId];
        }, 3);
    }

    public function serviceActive(Request $r, int $businessId, int $serviceId)
    {
        Actor::business($r, $businessId);
        $data = $r->validate(['active' => 'required_without:isActive|boolean', 'isActive' => 'required_without:active|boolean']);
        abort_if(isset($data['active'], $data['isActive']) && (bool) $data['active'] !== (bool) $data['isActive'], 422);
        DB::transaction(function () use ($r, $businessId, $serviceId, $data) {
            $business = Actor::business($r, $businessId, true);
            $service = DB::table('services')->where('business_id', $businessId)->where('id', $serviceId)->lockForUpdate()->first() ?? abort(404);
            $active = (bool) ($data['active'] ?? $data['isActive']);
            abort_if($active && ! ActivityCatalog::canActivate($business, $service), 409, 'Only services in the current activity can be activated.');
            DB::table('services')->where('id', $serviceId)->update(['active' => $active, 'updated_at' => now()]);
        }, 3);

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

        return Storage::disk('local')->response($b->photo_path, null, [
            'Content-Type' => 'image/jpeg', 'Cache-Control' => 'no-store, private',
            'X-Content-Type-Options' => 'nosniff', 'Cross-Origin-Resource-Policy' => 'same-origin',
        ]);
    }

    public function uploadPhoto(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);
        $length = $r->header('Content-Length');
        abort_if(is_numeric($length) && (int) $length > BusinessPhotoService::MaxInputBytes, 413);
        $bytes = stream_get_contents($r->getContent(true), BusinessPhotoService::MaxInputBytes + 1);
        abort_unless(is_string($bytes), 422);
        $this->photos->replace(Actor::id($r), $businessId, $bytes, (string) $r->header('Content-Type'));

        return response()->noContent();
    }

    public function removePhoto(Request $r, int $businessId)
    {
        $this->photos->remove(Actor::id($r), $businessId);

        return response()->noContent();
    }
}
