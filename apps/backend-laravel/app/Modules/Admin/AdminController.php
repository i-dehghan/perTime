<?php

namespace App\Modules\Admin;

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
        return $this->catalog->fields($categoryId);
    }

    public function providerFields(Request $r, int $businessId, int $serviceId)
    {
        return $this->catalog->providerFields($r, $businessId, $serviceId);
    }

    public function providerSaveField(Request $r, int $businessId, int $serviceId, ?int $id = null)
    {
        $b = Actor::business($r, $businessId);
        abort_unless(DB::table('services')->where(['id' => $serviceId, 'business_id' => $businessId])->exists(), 404);
        $r->merge(['categoryId' => $b->category_id, 'required' => false]);

        return ['id' => $this->catalog->saveField($this->fieldInput($r), $id, $serviceId)];
    }
}
