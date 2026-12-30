<?php

namespace App\Modules\Admin;

use App\Support\Pagination;
use Carbon\CarbonImmutable;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class AdminReports
{
    public function summary(): array
    {
        $today = CarbonImmutable::now('Asia/Tehran')->startOfDay();
        $from = $today->subDays(6)->toDateString();
        $visits = DB::table('visits')->where('visited_on', '>=', $from)->where('visited_on', '<=', $today->toDateString())->selectRaw('visited_on,count(*) as total')->groupBy('visited_on')->pluck('total', 'visited_on');
        $bookings = DB::table('bookings')->whereBetween('date', [$from, $today->toDateString()])->selectRaw('date,count(*) as total')->groupBy('date')->pluck('total', 'date');
        $series = [];
        for ($i = 6; $i >= 0; $i--) {
            $day = $today->subDays($i)->toDateString();
            $series[] = ['date' => $day, 'visits' => (int) ($visits[$day] ?? 0), 'bookings' => (int) ($bookings[$day] ?? 0)];
        }
        $recent = DB::table('bookings as q')->join('businesses as b', 'b.id', '=', 'q.business_id')->join('services as s', 's.id', '=', 'q.service_id')
            ->select('q.id', 's.name', 'b.name as detail', 'q.status', 'q.date')->orderByDesc('q.id')->limit(8)->get();

        return ['customers' => DB::table('account_roles')->where('role', 'customer')->count(), 'businesses' => DB::table('businesses')->count(),
            'visits' => DB::table('visits')->count(), 'bookings' => DB::table('bookings')->count(), 'series' => $series,
            'statuses' => DB::table('bookings')->selectRaw('status as label,count(*) as total')->groupBy('status')->get(),
            'cities' => DB::table('businesses')->selectRaw('city as label,count(*) as total')->groupBy('city')->get(), 'recent' => $recent];
    }

    public function records(Request $request, string $kind)
    {
        // Explicit projection; never expose tokens, passwords, phone numbers, private visit notes, or payment credentials.
        $query = match ($kind) {
            'users' => DB::table('accounts as a')->select('a.id', 'a.display_name as name', 'a.mobile', 'a.active', 'a.created_at as date'),
            'services' => DB::table('services as s')->join('businesses as b', 'b.id', '=', 's.business_id')->join('categories as c', 'c.id', '=', 's.category_id')->select('s.id', 's.name', 'b.name as detail', 's.recurrence_days as status', 's.recurrence_unit as recurrenceUnit', 's.active', 'b.active as businessActive', 'c.active as categoryActive', 's.category_id', 'b.category_id as currentCategoryId', 's.created_at as date'),
            'visits' => DB::table('visits as v')->join('services as s', 's.id', '=', 'v.service_id')->join('businesses as b', 'b.id', '=', 'v.business_id')->select('v.id', 's.name', 'b.name as detail', 'v.provider_due as status', 'v.visited_on as date'),
            'bookings' => DB::table('bookings as q')->join('services as s', 's.id', '=', 'q.service_id')->join('businesses as b', 'b.id', '=', 'q.business_id')->select('q.id', 's.name', 'b.name as detail', 'q.status', 'q.date'),
            'notifications' => DB::table('notifications as n')->select('n.id', 'n.title as name', 'n.kind as detail', 'n.read_at', 'n.created_at as date'),
            default => abort(404)
        };

        return Pagination::apply($query->orderByDesc(match ($kind) {
            'users' => 'a.id','services' => 's.id','visits' => 'v.id','bookings' => 'q.id','notifications' => 'n.id'
        }), $request)->get()->map(function ($row) use ($kind) {
            if ($kind === 'users') {
                $row->detail = $row->mobile ? '••••'.substr($row->mobile, -4) : '—';
                $row->status = $row->active ? 'active' : 'inactive';
                unset($row->mobile,$row->active);
            }
            if ($kind === 'notifications') {
                $row->status = $row->read_at ? 'read' : 'unread';
                unset($row->read_at);
            }
            if ($kind === 'services') {
                $row->editable = (bool) $row->active && (bool) $row->businessActive && (bool) $row->categoryActive && (int) $row->category_id === (int) $row->currentCategoryId;
                unset($row->active, $row->businessActive, $row->categoryActive, $row->category_id, $row->currentCategoryId);
            }
            $row->id = (string) $row->id;
            $row->status = (string) $row->status;

            return $row;
        });
    }
}
