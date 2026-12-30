<?php

namespace App\Modules\Admin;

use App\Modules\Catalog\ActivityCatalog;
use App\Modules\Identity\Mobile;
use App\Modules\Visits\Domain\ServiceRecurrence;
use App\Support\Actor;
use App\Support\Pagination;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Validation\ValidationException;

final class CatalogAdministration
{
    /** Administrator can revise catalog details, without changing scope, status or history. */
    public function reviseService(int $id, array $input): string
    {
        return DB::transaction(function () use ($id, $input) {
            $businessId = DB::table('services')->where('id', $id)->value('business_id') ?? abort(404);
            // Same lock order as provider catalog and booking commands.
            $business = DB::table('businesses')->where('id', $businessId)->lockForUpdate()->first() ?? abort(404);
            $service = DB::table('services')->where('id', $id)->where('business_id', $businessId)->lockForUpdate()->first() ?? abort(404);
            abort_unless((bool) $business->active && ActivityCatalog::canOffer($business, $service), 409, 'The service is not offered in the current activity.');
            $name = trim($input['name']);
            abort_if($name === '', 422);
            abort_if($name !== $service->name && DB::table('bookings')->where('business_id', $businessId)->where('service_id', $id)->exists(), 409, 'Booking history prevents renaming the service.');
            abort_if(DB::table('services')->where(['business_id' => $businessId, 'category_id' => $service->category_id, 'name' => $name])->where('id', '<>', $id)->exists(), 409, 'Duplicate service name in this activity.');
            abort_if(! isset($input['recurrenceUnit']) && $service->recurrence_unit !== 'day' && (int) $service->recurrence_days !== (int) $input['intervalDays'], 422);
            $unit = $input['recurrenceUnit'] ?? $service->recurrence_unit;
            abort_unless(ServiceRecurrence::valid((int) $input['intervalDays'], $unit), 422);
            DB::table('services')->where('id', $id)->update(['name' => $name, 'recurrence_days' => $input['intervalDays'], 'recurrence_unit' => $unit, 'updated_at' => now()]);

            return (string) $id;
        }, 3);
    }

    private function categoryDto(object $c): array
    {
        return ['id' => (string) $c->id, 'name' => $c->name, 'parentId' => $c->parent_id === null ? null : (string) $c->parent_id,
            'defaultIntervalDays' => $c->default_interval_days === null ? null : (int) $c->default_interval_days, 'active' => (bool) $c->active];
    }

    public function categories(): array
    {
        return DB::table('categories')->orderBy('name')->get()->map(fn ($c) => $this->categoryDto($c))->all();
    }

    public function saveCategory(array $input, ?int $id): string
    {
        return DB::transaction(function () use ($input, $id) {
            $parent = isset($input['parentId']) ? (int) $input['parentId'] : null;
            $existing = $id !== null ? DB::table('categories')->where('id', $id)->lockForUpdate()->first() : null;
            if ($id !== null && ! $existing) {
                abort(404);
            }
            $visited = [];
            for ($cursor = $parent; $cursor !== null;) {
                abort_if($cursor === $id || isset($visited[$cursor]), 422, 'Category hierarchy cannot contain a cycle.');
                $visited[$cursor] = true;
                $row = DB::table('categories')->where('id', $cursor)->first() ?? abort(422, 'Unknown parent category.');
                $cursor = $row->parent_id === null ? null : (int) $row->parent_id;
            }
            $name = trim($input['name']);
            if (DB::table('categories')->where('name', $name)->when($id, fn ($q) => $q->where('id', '<>', $id))->exists()) {
                abort(409, 'Duplicate category.');
            }
            $values = ['name' => $name, 'parent_id' => $parent, 'default_interval_days' => $input['defaultIntervalDays'] ?? null, 'updated_at' => now()];
            if ($id === null) {
                return (string) DB::table('categories')->insertGetId($values + ['active' => true, 'created_at' => now()]);
            }
            DB::table('categories')->where('id', $id)->update($values);

            return (string) $id;
        }, 3);
    }

    private function fieldDto(object $f): array
    {
        return ['id' => (string) $f->id, 'categoryId' => (string) $f->category_id, 'serviceId' => $f->service_id === null ? null : (string) $f->service_id,
            'label' => $f->label, 'type' => $f->type, 'required' => (bool) $f->required, 'options' => json_decode($f->options ?? '[]', true) ?: [],
            'version' => (int) $f->version, 'isActive' => (bool) $f->active, 'active' => (bool) $f->active];
    }

    public function fields(?int $category = null, ?int $service = null): array
    {
        return DB::table('field_definitions')->when($category, fn ($q) => $q->where('category_id', $category))
            ->when($service, fn ($q) => $q->where(fn ($w) => $w->whereNull('service_id')->orWhere('service_id', $service)), fn ($q) => $q->whereNull('service_id'))
            ->orderBy('id')->get()->map(fn ($f) => $this->fieldDto($f))->all();
    }

    public function saveField(array $data, ?int $id = null, ?int $serviceId = null): string
    {
        return DB::transaction(function () use ($data, $id, $serviceId) {
            $category = (int) $data['categoryId'];
            abort_unless(DB::table('categories')->where('id', $category)->exists(), 422);
            $existing = $id ? DB::table('field_definitions')->where('id', $id)->lockForUpdate()->first() : null;
            if ($id && ! $existing) {
                abort(404);
            }
            if ($existing && ((int) $existing->category_id !== $category || ($existing->service_id === null ? null : (int) $existing->service_id) !== $serviceId)) {
                abort(409, 'Field scope is immutable.');
            }
            $label = trim($data['label']);
            $options = array_values(array_unique(array_map('trim', $data['options'] ?? [])));
            if ($data['type'] === 'select' && (count($options) < 2 || count($options) > 30 || in_array('', $options, true))) {
                throw ValidationException::withMessages(['options' => 'Select fields require at least two unique options.']);
            }
            if ($data['type'] !== 'select') {
                $options = [];
            }
            $duplicate = DB::table('field_definitions')->where('category_id', $category)->where('label', $label)
                ->where(fn ($q) => $serviceId === null ? $q->whereNull('service_id') : $q->whereNull('service_id')->orWhere('service_id', $serviceId))
                ->when($id, fn ($q) => $q->where('id', '<>', $id))->exists();
            abort_if($duplicate, 409, 'Duplicate field label.');
            if ($serviceId === null) {
                abort_if(DB::table('field_definitions')->where('category_id', $category)->where('label', $label)->whereNotNull('service_id')->where('active', true)->exists(), 409, 'Service field already uses this label.');
            }
            $version = ($existing?->version ?? 0) + 1;
            $values = ['category_id' => $category, 'service_id' => $serviceId, 'label' => $label, 'type' => $data['type'],
                'required' => $serviceId === null ? ($data['required'] ?? false) : false, 'options' => json_encode($options, JSON_UNESCAPED_UNICODE),
                'version' => $version, 'active' => $data['isActive'] ?? $existing?->active ?? true, 'updated_at' => now()];
            if ($id === null) {
                $id = (int) DB::table('field_definitions')->insertGetId($values + ['created_at' => now()]);
            } else {
                DB::table('field_definitions')->where('id', $id)->update($values);
            }
            DB::table('field_definition_versions')->insert(['field_id' => $id, 'version' => $version,
                'snapshot' => json_encode($values, JSON_UNESCAPED_UNICODE), 'created_at' => now(), 'updated_at' => now()]);

            return (string) $id;
        }, 3);
    }

    public function businessList(Request $request): array
    {
        $q = DB::table('businesses as b')->join('accounts as a', 'a.id', '=', 'b.owner_id')->join('categories as c', 'c.id', '=', 'b.category_id')
            ->select('b.*', 'a.display_name as owner_name', 'a.mobile', 'c.name as category_name')
            ->selectSub(DB::table('services as s')->selectRaw('count(*)')->whereColumn('s.business_id', 'b.id')->whereColumn('s.category_id', 'b.category_id')->where('s.active', true), 'active_services')
            ->orderBy('b.id');

        return Pagination::apply($q, $request)->get()->map(fn ($b) => [
            'id' => (string) $b->id, 'name' => $b->name, 'categoryId' => (string) $b->category_id, 'categoryName' => $b->category_name, 'ownerName' => $b->owner_name,
            'ownerHint' => $b->mobile ? '••••'.substr($b->mobile, -4) : '—', 'province' => $b->province, 'city' => $b->city, 'address' => $b->address,
            'activeServices' => (int) $b->active_services, 'status' => $b->active ? 'registered' : 'inactive', 'detail' => $b->city, 'date' => $b->created_at,
        ])->all();
    }

    public function saveBusiness(array $data, ?int $id): string
    {
        return DB::transaction(function () use ($data, $id) {
            $category = (int) $data['categoryId'];
            abort_unless(DB::table('categories')->where(['id' => $category, 'active' => true])->exists(), 422);
            $existing = $id ? DB::table('businesses')->where('id', $id)->lockForUpdate()->first() : null;
            if ($id && ! $existing) {
                abort(404);
            }
            if ($existing) {
                $owner = (int) $existing->owner_id;
                if (! empty($data['ownerMobile'])) {
                    abort_unless(DB::table('accounts')->where('id', $owner)->where('mobile', Mobile::normalize($data['ownerMobile']))->exists(), 409);
                }
                ActivityCatalog::checkTransition($existing, $category);
            } else {
                if (empty($data['ownerMobile'])) {
                    throw ValidationException::withMessages(['ownerMobile' => 'Verified provider mobile required.']);
                }
                $owner = DB::table('accounts as a')->join('account_roles as r', 'r.account_id', '=', 'a.id')->where('a.mobile', Mobile::normalize($data['ownerMobile']))->where('r.role', 'provider')->where('a.active', true)->value('a.id') ?? abort(404);
            }
            $name = trim($data['name']);
            abort_if(DB::table('businesses')->where(['owner_id' => $owner, 'name' => $name])->when($id, fn ($q) => $q->where('id', '<>', $id))->exists(), 409, 'Duplicate business.');
            $values = ['name' => $name, 'category_id' => $category, 'province' => $data['province'], 'city' => $data['city'], 'address' => $data['address'] ?? '', 'updated_at' => now()];
            if ($id === null) {
                return (string) DB::table('businesses')->insertGetId($values + ['owner_id' => $owner, 'created_at' => now(), 'active' => true, 'listed' => true]);
            }
            DB::table('businesses')->where('id', $id)->update($values);

            return (string) $id;
        }, 3);
    }

    public function providerFields(Request $request, int $businessId, int $serviceId): array
    {
        Actor::business($request, $businessId);
        $service = DB::table('services')->where(['id' => $serviceId, 'business_id' => $businessId])->first() ?? abort(404);

        return $this->fields((int) $service->category_id, $serviceId);
    }
}
