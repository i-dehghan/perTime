<?php

namespace App\Modules\Catalog;

use App\Modules\Catalog\Domain\ActivityPolicy;
use Illuminate\Database\Query\Builder;
use Illuminate\Support\Facades\DB;
use LogicException;

/** Shared catalog boundary; callers must hold the business write lock before mutations. */
final class ActivityCatalog
{
    public static function checkTransition(object $business, int $target): void
    {
        if (DB::transactionLevel() < 1) {
            throw new LogicException('Activity change must join the business transaction.');
        }
        abort_unless(DB::table('categories')->where(['id' => $target, 'active' => true])->exists(), 422);
        $active = DB::table('services')->where('business_id', $business->id)->where('active', true)->get(['category_id', 'active']);
        abort_if($active->contains(fn ($service) => ActivityPolicy::conflicts($target, (int) $service->category_id, (bool) $service->active)), 409, 'Deactivate active services of the old category first.');
    }

    /** Query current, active services belonging to an active category only. */
    public static function offered(int $businessId): Builder
    {
        return DB::table('services')->where('services.business_id', $businessId)->where('services.active', true)
            ->whereExists(fn ($q) => $q->selectRaw('1')->from('businesses as current_business')
                ->join('categories as current_category', 'current_category.id', '=', 'current_business.category_id')
                ->whereColumn('current_business.id', 'services.business_id')->whereColumn('current_business.category_id', 'services.category_id')
                ->where('current_business.active', true)->where('current_category.active', true));
    }

    public static function canOffer(object $business, object $service): bool
    {
        return ActivityPolicy::offered((int) $business->category_id, (int) $service->category_id, (bool) $service->active,
            DB::table('categories')->where('id', $service->category_id)->where('active', true)->exists());
    }

    public static function canActivate(object $business, object $service): bool
    {
        return ActivityPolicy::offered((int) $business->category_id, (int) $service->category_id, true,
            DB::table('categories')->where('id', $service->category_id)->where('active', true)->exists());
    }
}
