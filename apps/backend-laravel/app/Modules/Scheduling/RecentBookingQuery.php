<?php

namespace App\Modules\Scheduling;

use App\Modules\Scheduling\Domain\RecentBookingWindow;
use Illuminate\Support\Facades\DB;

final class RecentBookingQuery
{
    private const PAGE_SIZE = 20;

    public function read(int $actor, int $page): array
    {
        $window = new RecentBookingWindow(now()->toDateTimeImmutable());
        $rows = DB::table('bookings as bk')->join('services as s', 's.id', '=', 'bk.service_id')
            ->join('businesses as b', 'b.id', '=', 'bk.business_id')
            ->where('bk.customer_id', $actor)->where('b.active', true)->whereBetween('bk.date', [$window->from, $window->through])
            ->whereExists(fn ($q) => $q->selectRaw('1')->from('relationships as rel')->whereColumn('rel.business_id', 'bk.business_id')->whereColumn('rel.customer_id', 'bk.customer_id')->where('rel.state', 'granted'))
            ->orderByDesc('bk.date')->orderByDesc('bk.start_time')->orderByDesc('bk.id')
            ->offset(($page - 1) * self::PAGE_SIZE)->limit(self::PAGE_SIZE + 1)
            ->get(['bk.id', 'bk.business_id', 'bk.date', 'bk.start_time', 'bk.end_time', 'bk.status', 's.name as service_name', 'b.name as business_name']);

        return ['from' => $window->from, 'through' => $window->through, 'hasMore' => $rows->count() > self::PAGE_SIZE,
            'items' => $rows->take(self::PAGE_SIZE)->map(fn ($row) => [
                'id' => (string) $row->id, 'businessId' => (string) $row->business_id, 'businessName' => $row->business_name, 'serviceName' => $row->service_name,
                'date' => $row->date, 'start' => $row->start_time, 'end' => $row->end_time, 'status' => $row->status,
            ])->values()->all()];
    }
}
