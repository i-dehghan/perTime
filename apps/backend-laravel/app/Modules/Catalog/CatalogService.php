<?php

namespace App\Modules\Catalog;

use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class CatalogService
{
    public function directory(int $customerId)
    {
        return DB::table('businesses as b')->join('categories as c', 'c.id', '=', 'b.category_id')
            ->leftJoin('categories as p', 'p.id', '=', 'c.parent_id')
            ->leftJoin('relationships as r', function ($join) use ($customerId) {
                $join->on('r.business_id', '=', 'b.id')->where('r.customer_id', $customerId)->where('r.state', 'granted');
            })
            ->where('b.active', true)->select('b.*', 'c.name as category_name', 'c.parent_id', 'p.name as main_category_name', 'r.id as relationship_id', 'r.is_saved', 'r.is_muted')
            ->selectRaw('CASE WHEN r.id IS NULL THEN 0 ELSE 1 END AS member_rank');
    }

    public function summary(object $b, bool $private = false): array
    {
        $member = isset($b->member_rank) && (int) $b->member_rank === 1;
        $result = ['id' => (string) $b->id, 'name' => $b->name, 'city' => $b->city, 'categoryId' => (string) $b->category_id, 'categoryName' => $b->category_name,
            'mainCategoryId' => (string) ($b->parent_id ?? $b->category_id), 'mainCategoryName' => $b->main_category_name ?? $b->category_name,
            'isSaved' => $member && (bool) ($b->is_saved ?? false), 'isMember' => $member, 'hasPhoto' => ($private || $member) && $b->photo_path !== null, 'isMuted' => $member && (bool) ($b->is_muted ?? false)];
        if ($private || $member) {
            $result += ['province' => $b->province, 'address' => $b->address, 'bookingCapacity' => (int) $b->booking_capacity,
                'latitude' => $b->latitude === null ? null : (float) $b->latitude, 'longitude' => $b->longitude === null ? null : (float) $b->longitude];
        }

        return $result;
    }

    /** Discovery only reveals a relationship belonging to the authenticated phone/account. */
    private function discovery(Request $r)
    {
        $customer = Actor::id($r);
        $mobile = $r->attributes->get('identity')->mobile;

        return $this->directory($customer)
            ->leftJoin('relationships as own', function ($join) use ($customer, $mobile) {
                $join->on('own.business_id', '=', 'b.id')->where('own.mobile', $mobile)
                    ->where(fn ($q) => $q->whereNull('own.customer_id')->orWhere('own.customer_id', $customer));
            })
            ->addSelect('own.state as membership_state', 'own.direction as membership_direction')
            ->where(fn ($q) => $q->where('b.listed', true)->orWhereNotNull('r.id'));
    }

    private function discoverySummary(object $business): array
    {
        return $this->summary($business) + ['membershipState' => $business->membership_state ?? null, 'direction' => $business->membership_direction ?? null];
    }

    public function publicProfile(Request $r, int $businessId): array
    {
        // Unlike the existing combined member directory, public profile reads
        // only its explicitly allowed columns. Never select private coordinates,
        // address, contact fields or the photo storage path into this projection.
        $b = $this->discovery($r)->where('b.id', $businessId)
            ->select('b.id', 'b.name', 'b.city', 'b.category_id', 'c.name as category_name', 'c.parent_id', 'p.name as main_category_name', 'r.is_saved', 'r.is_muted', 'own.state as membership_state', 'own.direction as membership_direction')
            ->selectRaw('CASE WHEN r.id IS NULL THEN 0 ELSE 1 END AS member_rank')
            ->selectRaw('CASE WHEN b.photo_path IS NULL THEN 0 ELSE 1 END AS photo_exists')->first() ?? abort(404);
        $member = (int) $b->member_rank === 1;

        return ['id' => (string) $b->id, 'name' => $b->name, 'city' => $b->city, 'categoryId' => (string) $b->category_id, 'categoryName' => $b->category_name,
            'mainCategoryId' => (string) ($b->parent_id ?? $b->category_id), 'mainCategoryName' => $b->main_category_name ?? $b->category_name,
            'isSaved' => $member && (bool) $b->is_saved, 'isMember' => $member, 'hasPhoto' => $member && (bool) $b->photo_exists, 'isMuted' => $member && (bool) $b->is_muted,
            'membershipState' => $b->membership_state, 'direction' => $b->membership_direction];
    }

    public function explore(Request $r, array $params): array
    {
        $query = $this->discovery($r);
        if (! empty($params['query'])) {
            $filter = '%'.str_replace(['%', '_'], ['\\%', '\\_'], $params['query']).'%';
            $query->where(fn ($q) => $q->where('b.name', 'like', $filter)->orWhere('b.city', 'like', $filter));
        }
        if (! empty($params['category'])) {
            $query->where(fn ($q) => $q->where('c.id', $params['category'])->orWhere('c.parent_id', $params['category']));
        }
        if (! empty($params['savedOnly'])) {
            $query->where('r.is_saved', true);
        }
        if (isset($params['afterId'],$params['afterMember'])) {
            if ($params['afterMember']) {
                $query->where(fn ($q) => $q->whereNull('r.id')->orWhere(fn ($q) => $q->whereNotNull('r.id')->where('b.id', '>', $params['afterId'])));
            } else {
                $query->whereNull('r.id')->where('b.id', '>', $params['afterId']);
            }
        }
        $size = (int) ($params['size'] ?? 12);
        $items = $query->orderByDesc('member_rank')->orderBy('b.id')->limit($size + 1)->get();
        $categories = DB::table('categories')->where('active', true)->orderBy('name')->get(['id', 'name'])->map(fn ($c) => ['id' => (string) $c->id, 'name' => $c->name]);

        return ['items' => $items->take($size)->map(fn ($b) => $this->discoverySummary($b))->values(), 'hasMore' => $items->count() > $size, 'categories' => $categories];
    }

    public function list(Request $r): array
    {
        if (Actor::role($r) === 'customer') {
            $q = $this->directory(Actor::id($r))->whereNotNull('r.id');
        } else {
            $q = DB::table('businesses as b')->join('categories as c', 'c.id', '=', 'b.category_id')
                ->leftJoin('categories as p', 'p.id', '=', 'c.parent_id')->where('b.owner_id', Actor::id($r))->where('b.active', true)
                ->select('b.*', 'c.name as category_name', 'c.parent_id', 'p.name as main_category_name');
        }
        $size = max(1, min(100, (int) $r->query('size', 100)));
        $page = max(1, (int) $r->query('page', 1));

        return $q->orderBy('b.id')->forPage($page, $size)->get()->map(fn ($b) => $this->summary($b, true))->all();
    }

    public function services(int $bid, bool $activeOnly): array
    {
        $q = $activeOnly ? ActivityCatalog::offered($bid) : DB::table('services')->where('business_id', $bid);

        return $q->orderBy('name')->get()->map(fn ($s) => ['id' => (string) $s->id, 'name' => $s->name, 'categoryId' => (string) $s->category_id, 'intervalDays' => (int) $s->recurrence_days, 'recurrenceUnit' => $s->recurrence_unit, 'durationMinutes' => $s->duration_minutes !== null ? (int) $s->duration_minutes : null, 'isActive' => (bool) $s->active])->all();
    }
}
