<?php

namespace App\Modules\Admin;

use App\Modules\Catalog\ActivityCatalog;
use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class AdminController
{
    public function __construct(private readonly CatalogAdministration $catalog, private readonly AdminReports $reports) {}

    public function summary()
    {
        return $this->reports->summary();
    }

    public function records(Request $r, string $kind)
    {
        return response()->json($this->reports->records($r, $kind));
    }

    public function businesses(Request $r)
    {
        return $this->catalog->businessList($r);
    }

    public function categories()
    {
        return $this->catalog->categories();
    }

    public function fields()
    {
        return $this->catalog->fields();
    }

    public function saveCategory(Request $r, ?int $id = null)
    {
        $data = $r->validate(['name' => 'required|string|max:120', 'parentId' => 'nullable|integer|min:1', 'defaultIntervalDays' => 'nullable|integer|min:1|max:3650']);

        return ['id' => $this->catalog->saveCategory($data, $id)];
    }

    private function fieldInput(Request $r): array
    {
        return $r->validate(['categoryId' => 'required|integer|min:1', 'label' => 'required|string|max:100', 'type' => 'required|in:text,number,select', 'required' => 'sometimes|boolean', 'options' => 'nullable|array|max:30', 'options.*' => 'string|max:100', 'isActive' => 'sometimes|boolean']);
    }

    public function saveField(Request $r, ?int $id = null)
    {
        return ['id' => $this->catalog->saveField($this->fieldInput($r), $id)];
    }

    public function saveBusiness(Request $r, ?int $id = null)
    {
        $data = $r->validate(['name' => 'required|string|max:150', 'categoryId' => 'required|integer|min:1', 'ownerMobile' => 'nullable|string|max:64', 'province' => 'required|string|max:80', 'city' => 'required|string|max:80', 'address' => 'nullable|string|max:500']);

        return ['id' => $this->catalog->saveBusiness($data, $id)];
    }

    public function reviseService(Request $r, int $id)
    {
        $data = $r->validate(['name' => 'required|string|max:120', 'intervalDays' => 'required|integer|between:1,3650', 'recurrenceUnit' => 'sometimes|in:hour,day,month,year']);

        return ['id' => $this->catalog->reviseService($id, $data)];
    }

    public function reminderDefault()
    {
        return ['days' => (int) (DB::table('platform_settings')->where('key', 'reminder_default')->value('value') ?? 3)];
    }

    public function saveReminderDefault(Request $r)
    {
        $d = $r->validate(['days' => 'required|integer|min:1|max:30']);
        DB::table('platform_settings')->updateOrInsert(['key' => 'reminder_default'], ['value' => (string) $d['days'], 'created_at' => now(), 'updated_at' => now()]);

        return response()->noContent();
    }

    public function categoryFields(Request $r, int $categoryId)
    {
        abort_unless(DB::table('businesses as b')->join('categories as c', 'c.id', '=', 'b.category_id')->where('b.owner_id', Actor::id($r))->where('b.category_id', $categoryId)->where('b.active', true)->where('c.active', true)->exists(), 404);

        return $this->catalog->fields($categoryId);
    }

    public function providerFields(Request $r, int $businessId, int $serviceId)
    {
        return $this->catalog->providerFields($r, $businessId, $serviceId);
    }

    public function providerSaveField(Request $r, int $businessId, int $serviceId, ?int $id = null)
    {
        return DB::transaction(function () use ($r, $businessId, $serviceId, $id) {
            $business = Actor::business($r, $businessId, true);
            $service = DB::table('services')->where(['id' => $serviceId, 'business_id' => $businessId])->first() ?? abort(404);
            abort_unless(ActivityCatalog::canOffer($business, $service), 409);
            $r->merge(['categoryId' => $service->category_id, 'required' => false]);

            return ['id' => $this->catalog->saveField($this->fieldInput($r), $id, $serviceId)];
        }, 3);
    }
}
