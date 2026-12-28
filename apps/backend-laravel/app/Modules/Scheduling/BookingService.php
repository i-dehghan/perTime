<?php

namespace App\Modules\Scheduling;

use App\Modules\Catalog\ActivityCatalog;
use App\Modules\Notifications\BookingRevision;
use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;

final class BookingService
{
    private const ACTIVE = ['pending', 'accepted'];

    public static function timezone(): string
    {
        return config('pertime.timezone');
    }

    public static function weekday(string $date): int
    {
        return (Carbon::parse($date, self::timezone())->dayOfWeek + 1) % 7;
    }

    public static function minutes(string $time): int
    {
        return ((int) substr($time, 0, 2)) * 60 + (int) substr($time, 3, 2);
    }

    public static function hhmm(int $minutes): string
    {
        return sprintf('%02d:%02d', intdiv($minutes, 60), $minutes % 60);
    }

    public function intervals(int $bid): array
    {
        return DB::table('work_intervals')->where('business_id', $bid)->orderBy('weekday')->orderBy('ordinal')->get()
            ->map(fn ($i) => ['weekday' => (int) $i->weekday, 'ordinal' => (int) $i->ordinal, 'start' => $i->start_time, 'end' => $i->end_time])->all();
    }

    public function holidays(int $bid): array
    {
        return DB::table('holidays')->where('business_id', $bid)->orderBy('date')->pluck('date')->all();
    }

    public function options(Request $r, int $bid): array
    {
        $b = Actor::business($r, $bid);
        $relation = DB::table('relationships')->where('business_id', $bid)->where('customer_id', Actor::id($r))->where('state', 'granted')->first();

        return ['services' => ActivityCatalog::offered($bid)->orderBy('name')->get()->map(fn ($s) => ['id' => (string) $s->id, 'name' => $s->name, 'durationMinutes' => $s->duration_minutes === null ? null : (int) $s->duration_minutes]),
            'workIntervals' => $this->intervals($bid), 'holidays' => $this->holidays($bid), 'isMuted' => (bool) $relation->is_muted, 'slotMinutes' => (int) $b->slot_minutes];
    }

    public function slots(object $b, string $date, int $customer, ?int $exclude = null, bool $ignoreBookings = false, ?int $durationOverride = null): array
    {
        $now = now(self::timezone());
        if ($date < $now->toDateString() || $date > $now->copy()->addYear()->toDateString() || in_array($date, $this->holidays($b->id), true)) {
            return [];
        }
        $step = (int) $b->slot_minutes;
        $duration = $durationOverride ?? $step;
        abort_unless($step >= 5 && $step <= 240 && $duration >= 5 && $duration <= 240, 500);
        $windows = DB::table('work_intervals')->where('business_id', $b->id)->where('weekday', self::weekday($date))->orderBy('ordinal')->get();
        $q = DB::table('bookings')->where('date', $date)->whereIn('status', self::ACTIVE)->where(fn ($q) => $q->where('business_id', $b->id)->orWhere('customer_id', $customer));
        if ($exclude) {
            $q->where('id', '!=', $exclude);
        }
        $booked = $ignoreBookings ? collect() : $q->get();
        $result = [];
        foreach ($windows as $w) {
            for ($from = self::minutes($w->start_time),$last = self::minutes($w->end_time); $from + $duration <= $last; $from += $step) {
                $start = self::hhmm($from);
                $end = self::hhmm($from + $duration);
                if ($date === $now->toDateString() && $start <= $now->format('H:i')) {
                    continue;
                }
                $overlap = $booked->filter(fn ($x) => $x->start_time < $end && $x->end_time > $start);
                if ($overlap->contains(fn ($x) => (int) $x->customer_id === $customer)) {
                    continue;
                }
                // Check maximum simultaneous count for mixed historical slot durations.
                $peak = $this->peak($overlap->filter(fn ($x) => (int) $x->business_id === (int) $b->id)->all(), $start, $end);
                if ($peak >= (int) $b->booking_capacity) {
                    continue;
                }
                $result[] = ['start' => $start, 'end' => $end];
            }
        }

        return $result;
    }

    private function peak(array $bookings, string $start = '00:00', string $end = '23:59'): int
    {
        $events = [];
        foreach ($bookings as $b) {
            $a = max($start, $b->start_time);
            $z = min($end, $b->end_time);
            if ($a < $z) {
                $events[$a] = ($events[$a] ?? 0) + 1;
                $events[$z] = ($events[$z] ?? 0) - 1;
            }
        }
        ksort($events);
        $n = 0;
        $max = 0;
        foreach ($events as $delta) {
            $n += $delta;
            $max = max($max, $n);
        }

        return $max;
    }

    public function availability(Request $r, int $bid, string $date, ?int $exclude, ?int $serviceId = null): array
    {
        $b = Actor::business($r, $bid);
        if ($exclude) {
            $booking = DB::table('bookings')->where('id', $exclude)->where('customer_id', Actor::id($r))->where('business_id', $bid)->whereIn('status', self::ACTIVE)->first() ?? abort(404);
            abort_if($serviceId !== null && $serviceId !== (int) $booking->service_id, 422);
            $serviceId = (int) $booking->service_id;
        }

        $offer = $serviceId === null ? null : $this->activeService($bid, $serviceId);

        return $this->slots($b, $date, Actor::id($r), $exclude, false, $offer?->duration_minutes === null ? null : (int) $offer->duration_minutes);
    }

    private function activeService(int $businessId, int $serviceId): object
    {
        return ActivityCatalog::offered($businessId)->where('id', $serviceId)->first() ?? abort(404);
    }

    private function lockCustomer(int $customerId): void
    {
        abort_unless(DB::table('accounts')->where('id', $customerId)->where('active', true)->lockForUpdate()->first(), 404);
    }

    private function validateSlot(object $business, int $customer, array $input, ?int $exclude = null, ?int $duration = null): void
    {
        abort_unless(in_array(['start' => $input['start'], 'end' => $input['end']], $this->slots($business, $input['date'], $customer, $exclude, false, $duration), true), 409, 'Selected slot is unavailable.');
    }

    public function create(Request $r, int $bid, array $data): array
    {
        return DB::transaction(function () use ($r, $bid, $data) {
            $b = Actor::business($r, $bid, true);
            $customer = Actor::id($r);
            $this->lockCustomer($customer);
            // Revalidate membership after business lock (consent uses same order).
            Actor::business($r, $bid);
            $offer = $this->activeService($bid, (int) $data['serviceId']);
            $this->validateSlot($b, $customer, $data, null, $offer->duration_minutes === null ? null : (int) $offer->duration_minutes);
            $id = DB::table('bookings')->insertGetId(['business_id' => $bid, 'customer_id' => $customer, 'service_id' => $data['serviceId'], 'date' => $data['date'], 'start_time' => $data['start'], 'end_time' => $data['end'], 'status' => 'pending', 'created_at' => now(), 'updated_at' => now()]);
            Actor::notify($b->owner_id, 'provider', 'booking_pending', 'درخواست نوبت جدید', 'یک درخواست نوبت جدید برای '.$b->name.' ثبت شد.');
            BookingRevision::changed($customer, (int) $b->owner_id);

            return ['id' => (string) $id];
        }, 3);
    }

    public function change(Request $r, int $bid, int $id, string $status, ?array $input = null): array
    {
        return DB::transaction(function () use ($r, $bid, $id, $status, $input) {
            $b = Actor::business($r, $bid, true);
            $q = DB::table('bookings')->where('business_id', $bid)->where('id', $id);
            if (Actor::role($r) === 'customer') {
                $q->where('customer_id', Actor::id($r));
            }
            $current = $q->lockForUpdate()->first() ?? abort(404);
            $this->lockCustomer($current->customer_id);
            $membership = DB::table('relationships')->where('business_id', $bid)->where('customer_id', $current->customer_id)->where('state', 'granted')->exists();
            abort_unless($membership, 404);
            if ($current->status === $status) {
                return ['id' => (string) $id];
            }
            abort_unless(in_array($current->status, self::ACTIVE, true), 409);
            if ($status === 'accepted' || $status === 'rejected') {
                abort_unless($current->status === 'pending', 409);
            }
            $update = ['updated_at' => now(), 'status' => $status];
            if ($status === 'rescheduled') {
                $offer = ActivityCatalog::offered($bid)->where('id', $current->service_id)->first() ?? abort(409, 'The previous service is no longer offered.');
                abort_if(isset($input['serviceId']) && (int) $input['serviceId'] !== (int) $current->service_id, 422);
                $this->validateSlot($b, $current->customer_id, $input, $id, $offer->duration_minutes === null ? null : (int) $offer->duration_minutes);
                $update += ['date' => $input['date'], 'start_time' => $input['start'], 'end_time' => $input['end']];
                $update['status'] = 'pending';
            }
            DB::table('bookings')->where('id', $id)->update($update);
            $recipient = Actor::role($r) === 'customer' ? $b->owner_id : $current->customer_id;
            $role = Actor::role($r) === 'customer' ? 'provider' : 'customer';
            Actor::notify($recipient, $role, 'booking_'.$status, 'تغییر وضعیت نوبت', 'وضعیت نوبت '.$b->name.' به روز شد.');
            BookingRevision::changed((int) $current->customer_id, (int) $b->owner_id);

            return ['id' => (string) $id];
        }, 3);
    }

    public function listing(Request $r, int $bid): array
    {
        $business = Actor::business($r, $bid);
        $availableCategories = DB::table('categories')->where('id', $business->category_id)->where('active', true)->exists();
        $query = DB::table('bookings as bk')->join('services as s', 's.id', '=', 'bk.service_id')->join('accounts as a', 'a.id', '=', 'bk.customer_id')
            ->where('bk.business_id', $bid)->whereExists(fn ($q) => $q->selectRaw('1')->from('relationships as rel')->whereColumn('rel.business_id', 'bk.business_id')->whereColumn('rel.customer_id', 'bk.customer_id')->where('rel.state', 'granted'));
        if (Actor::role($r) === 'customer') {
            $query->where('bk.customer_id', Actor::id($r));
        }
        $size = max(1, min(100, (int) $r->query('size', 100)));
        $page = max(1, (int) $r->query('page', 1));

        return $query->orderByDesc('bk.date')->orderBy('bk.start_time')->orderBy('bk.id')->forPage($page, $size)->get(['bk.*', 's.name as service_name', 's.category_id as service_category_id', 's.active as service_active', 'a.display_name'])->map(fn ($x) => ['id' => (string) $x->id, 'businessServiceId' => (string) $x->service_id, 'serviceName' => $x->service_name, 'serviceOffered' => $availableCategories && (bool) $x->service_active && (int) $x->service_category_id === (int) $business->category_id, 'categoryId' => (string) $x->service_category_id, 'customerName' => $x->display_name, 'date' => $x->date, 'start' => $x->start_time, 'end' => $x->end_time, 'status' => $x->status])->all();
    }

    public function schedule(Request $r, int $bid): array
    {
        $b = Actor::business($r, $bid);
        $intervals = collect($this->intervals($bid));
        $days = [];
        for ($i = 0; $i < 7; $i++) {
            $d = $intervals->where('weekday', $i)->values();
            $first = $d[0] ?? null;
            $second = $d[1] ?? null;
            $days[] = ['enabled' => $first !== null, 'start' => $first['start'] ?? '09:00', 'end' => $first['end'] ?? '13:00', 'second' => $second !== null, 'start2' => $second['start'] ?? '15:00', 'end2' => $second['end'] ?? '18:00'];
        }

        return ['days' => $days, 'holidays' => $this->holidays($bid), 'slotMinutes' => (int) $b->slot_minutes];
    }

    public function saveSchedule(Request $r, int $bid, array $data): void
    {
        $intervals = [];
        foreach ($data['days'] as $day => $d) {
            if (! $d['enabled']) {
                continue;
            }
            abort_unless($d['start'] < $d['end'], 422);
            $intervals[] = ['weekday' => $day, 'ordinal' => 1, 'start_time' => $d['start'], 'end_time' => $d['end']];
            if ($d['second']) {
                abort_unless($d['start2'] < $d['end2'] && $d['end'] <= $d['start2'], 422);
                $intervals[] = ['weekday' => $day, 'ordinal' => 2, 'start_time' => $d['start2'], 'end_time' => $d['end2']];
            }
        }
        abort_if(! $intervals, 422);
        DB::transaction(function () use ($r, $bid, $data, $intervals) {
            Actor::business($r, $bid, true);
            $future = DB::table('bookings')->where('business_id', $bid)->where('date', '>=', now(self::timezone())->toDateString())->whereIn('status', self::ACTIVE)->get();
            foreach ($future as $b) {
                abort_if(in_array($b->date, $data['holidays'], true), 409);
                abort_unless(collect($intervals)->contains(fn ($i) => $i['weekday'] === self::weekday($b->date) && $i['start_time'] <= $b->start_time && $i['end_time'] >= $b->end_time), 409);
            }
            DB::table('work_intervals')->where('business_id', $bid)->delete();
            DB::table('work_intervals')->insert(array_map(fn ($i) => $i + ['business_id' => $bid], $intervals));
            DB::table('holidays')->where('business_id', $bid)->delete();
            if ($data['holidays']) {
                DB::table('holidays')->insert(array_map(fn ($date) => ['business_id' => $bid, 'date' => $date], $data['holidays']));
            }
            DB::table('businesses')->where('id', $bid)->update(['slot_minutes' => $data['slotMinutes'], 'updated_at' => now()]);
        }, 3);
    }

    public function capacity(Request $r, int $bid, int $capacity): void
    {
        DB::transaction(function () use ($r, $bid, $capacity) {
            Actor::business($r, $bid, true);
            $future = DB::table('bookings')->where('business_id', $bid)->where('date', '>=', now(self::timezone())->toDateString())->whereIn('status', self::ACTIVE)->get()->groupBy('date');
            foreach ($future as $rows) {
                abort_if($this->peak($rows->all()) > $capacity, 409);
            }
            DB::table('businesses')->where('id', $bid)->update(['booking_capacity' => $capacity, 'updated_at' => now()]);
        }, 3);
    }
}
