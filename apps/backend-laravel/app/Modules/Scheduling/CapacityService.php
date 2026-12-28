<?php

namespace App\Modules\Scheduling;

use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;

final class CapacityService
{
    public function __construct(private BookingService $bookings) {}

    public function listing(Request $r, int $bid): array
    {
        Actor::business($r, $bid);

        return DB::table('capacity_watches as w')->join('services as s', 's.id', '=', 'w.service_id')
            ->where('w.business_id', $bid)->where('w.customer_id', Actor::id($r))->orderByDesc('w.id')->limit(100)->get(['w.*', 's.name'])->map(fn ($w) => [
                'id' => (string) $w->id, 'businessServiceId' => (string) $w->service_id, 'serviceName' => $w->name, 'date' => $w->date, 'start' => $w->start_time, 'end' => $w->end_time, 'isActive' => (bool) $w->active, 'fulfilledUtc' => $w->fulfilled_at ? Carbon::parse($w->fulfilled_at)->toISOString() : null,
            ])->all();
    }

    public function watch(Request $r, int $bid, array $data): array
    {
        return DB::transaction(function () use ($r, $bid, $data) {
            $b = Actor::business($r, $bid, true);
            $actor = Actor::id($r);
            abort_unless(DB::table('accounts')->where('id', $actor)->where('active', true)->lockForUpdate()->first(), 404);
            $relation = DB::table('relationships')->where('business_id', $bid)->where('customer_id', $actor)->where('state', 'granted')->first() ?? abort(404);
            abort_if($relation->is_muted, 409);
            $offer = DB::table('services')->where('business_id', $bid)->where('id', $data['serviceId'])->where('active', true)->first() ?? abort(404);
            abort_unless(in_array(['start' => $data['start'], 'end' => $data['end']], $this->bookings->slots($b, $data['date'], $actor, null, true, $offer->duration_minutes === null ? null : (int) $offer->duration_minutes), true), 409);
            $values = ['business_id' => $bid, 'customer_id' => $actor, 'service_id' => $data['serviceId'], 'relationship_id' => $relation->id, 'date' => $data['date'], 'start_time' => $data['start'], 'end_time' => $data['end']];
            $id = DB::table('capacity_watches')->where($values)->where('active', true)->value('id');
            if (! $id) {
                $id = DB::table('capacity_watches')->insertGetId($values + ['created_at' => now(), 'updated_at' => now()]);
            }

            return ['id' => (string) $id];
        }, 3);
    }

    public function stop(Request $r, int $bid, int $id): void
    {
        DB::transaction(function () use ($r, $bid, $id) {
            Actor::business($r, $bid, true);
            abort_unless(DB::table('capacity_watches')->where('id', $id)->where('business_id', $bid)->where('customer_id', Actor::id($r))->update(['active' => false, 'updated_at' => now()]), 404);
        }, 3);
    }

    public function generate(): int
    {
        $count = 0;
        DB::table('capacity_watches')->where('active', true)->orderBy('id')->chunkById(100, function ($rows) use (&$count) {
            foreach ($rows as $candidate) {
                $count += DB::transaction(function () use ($candidate) {
                    $b = DB::table('businesses')->where('id', $candidate->business_id)->where('active', true)->lockForUpdate()->first();
                    $a = DB::table('accounts')->where('id', $candidate->customer_id)->where('active', true)->lockForUpdate()->first();
                    $w = DB::table('capacity_watches')->where('id', $candidate->id)->where('active', true)->lockForUpdate()->first();
                    if (! $w) {
                        return 0;
                    }
                    $rel = DB::table('relationships')->where('id', $w->relationship_id)->where('customer_id', $w->customer_id)->where('business_id', $w->business_id)->where('state', 'granted')->first();
                    $now = now(BookingService::timezone());
                    if (! $b || ! $a || ! $rel || $w->date < $now->toDateString() || ($w->date === $now->toDateString() && $w->start_time <= $now->format('H:i'))) {
                        DB::table('capacity_watches')->where('id', $w->id)->update(['active' => false, 'updated_at' => now()]);

                        return 0;
                    }
                    if ($rel->is_muted) {
                        return 0;
                    }
                    $service = DB::table('services')->where('id', $w->service_id)->where('business_id', $w->business_id)->where('active', true)->first();
                    if (! $service || ! in_array(['start' => $w->start_time, 'end' => $w->end_time], $this->bookings->slots($b, $w->date, $w->customer_id, null, false, $service->duration_minutes === null ? null : (int) $service->duration_minutes), true)) {
                        return 0;
                    }
                    // Business/customer lock plus active state enforce atomic one-shot notification.
                    Actor::notify($w->customer_id, 'customer', 'capacity_open', 'ظرفیت خالی نوبت', 'ظرفیت خدمت '.$service->name.' در ساعت '.$w->start_time.' باز شد. برای رزرو وارد برنامه شوید.');
                    DB::table('capacity_watches')->where('id', $w->id)->update(['active' => false, 'fulfilled_at' => now(), 'updated_at' => now()]);

                    return 1;
                }, 3);
            }
        });

        return $count;
    }
}
