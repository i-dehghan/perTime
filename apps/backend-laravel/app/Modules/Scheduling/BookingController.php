<?php

namespace App\Modules\Scheduling;

use App\Support\Actor;
use Illuminate\Http\Request;

final class BookingController
{
    public function __construct(private BookingService $service, private CapacityService $capacityService) {}

    private function slot(Request $r, bool $create = false): array
    {
        $data = $r->validate(['date' => 'required|date_format:Y-m-d', 'start' => 'required|date_format:H:i', 'end' => 'required|date_format:H:i|after:start', 'serviceId' => $create ? 'required|integer|min:1' : 'nullable|integer|min:1']);

        return $data;
    }

    public function options(Request $r, int $businessId)
    {
        return $this->service->options($r, $businessId);
    }

    public function availability(Request $r, int $businessId)
    {
        $data = $r->validate(['date' => 'required|date_format:Y-m-d', 'exclude' => 'nullable|integer|min:1', 'serviceId' => 'nullable|integer|min:1']);

        return $this->service->availability($r, $businessId, $data['date'], $data['exclude'] ?? null, $data['serviceId'] ?? null);
    }

    public function recent(Request $r, RecentBookingQuery $query): array
    {
        $data = $r->validate(['page' => 'sometimes|integer|between:1,10000']);

        return $query->read(Actor::id($r), (int) ($data['page'] ?? 1));
    }

    public function listing(Request $r, int $businessId)
    {
        return $this->service->listing($r, $businessId);
    }

    public function create(Request $r, int $businessId)
    {
        return $this->service->create($r, $businessId, $this->slot($r, true));
    }

    public function reschedule(Request $r, int $businessId, int $id)
    {
        return $this->service->change($r, $businessId, $id, 'rescheduled', $this->slot($r));
    }

    public function cancel(Request $r, int $businessId, int $id)
    {
        return $this->service->change($r, $businessId, $id, 'cancelled');
    }

    public function status(Request $r, int $businessId, int $id)
    {
        return $this->service->change($r, $businessId, $id, $r->validate(['status' => 'required|in:accepted,rejected,cancelled'])['status']);
    }

    public function schedule(Request $r, int $businessId)
    {
        return $this->service->schedule($r, $businessId);
    }

    public function saveSchedule(Request $r, int $businessId)
    {
        $data = $r->validate(['days' => 'required|array|size:7', 'days.*.enabled' => 'required|boolean', 'days.*.second' => 'required|boolean',
            'days.*.start' => 'required|date_format:H:i', 'days.*.end' => 'required|date_format:H:i', 'days.*.start2' => 'required|date_format:H:i', 'days.*.end2' => 'required|date_format:H:i',
            'holidays' => 'present|array|max:366', 'holidays.*' => 'date_format:Y-m-d|distinct', 'slotMinutes' => 'required|integer|between:5,240']);
        abort_unless(array_is_list($data['days']) && array_is_list($data['holidays']), 422);
        $this->service->saveSchedule($r, $businessId, $data);

        return response()->noContent();
    }

    public function watches(Request $r, int $businessId)
    {
        return $this->capacityService->listing($r, $businessId);
    }

    public function watch(Request $r, int $businessId)
    {
        return $this->capacityService->watch($r, $businessId, $this->slot($r, true));
    }

    public function stopWatch(Request $r, int $businessId, int $id)
    {
        $this->capacityService->stop($r, $businessId, $id);

        return response()->noContent();
    }

    public function capacity(Request $r, int $businessId)
    {
        $this->service->capacity($r, $businessId, $r->validate(['capacity' => 'required|integer|between:1,100'])['capacity']);

        return response()->noContent();
    }
}
