<?php

namespace App\Modules\Visits;

use App\Support\Actor;
use Illuminate\Http\Request;

final class VisitController
{
    public function __construct(private readonly VisitService $visits) {}

    public function history(Request $request, int $businessId)
    {
        return response()->json($this->visits->history($request, $businessId));
    }

    public function create(Request $request, int $businessId)
    {
        $data = $request->validate(['customerId' => 'required|integer|min:1', 'serviceId' => 'required|integer|min:1',
            'visitedOn' => 'required|date_format:Y-m-d', 'visitTime' => 'nullable|date_format:H:i', 'providerDue' => 'nullable|date_format:Y-m-d',
            'note' => 'nullable|string|max:1000', 'requestId' => 'nullable|string|max:100', 'customFields' => 'nullable|array|max:100',
            'customFields.*.id' => 'required|integer|min:1', 'customFields.*.value' => 'nullable|string|max:200']);

        return response()->json(['id' => $this->visits->create($request, $businessId, $data)], 201);
    }

    public function recurring(Request $request, ?int $businessId = null)
    {
        return response()->json($this->visits->recurring($request, $businessId));
    }

    public function preferences(Request $request, int $businessId)
    {
        return response()->json($this->visits->preferences($request, $businessId));
    }

    public function savePreferences(Request $request, int $businessId)
    {
        $data = $request->validate(['weekdays' => 'required|integer|min:0|max:127', 'enabled' => 'required|boolean', 'leadDays' => 'required|integer|min:1|max:30', 'smsEnabled' => 'sometimes|boolean']);
        $this->visits->savePreferences($request, $businessId, $data);

        return response()->noContent();
    }

    public function mute(Request $request, int $businessId)
    {
        $data = $request->validate(['enabled' => 'required|boolean']);
        Actor::business($request, $businessId);
        $current = $this->visits->preferences($request, $businessId);
        $this->visits->savePreferences($request, $businessId, array_replace($current, $data));

        return response()->noContent();
    }

    public function override(Request $request, int $businessId, int $visitId)
    {
        $data = $request->validate(['reset' => 'sometimes|boolean', 'overrideDate' => 'required_unless:reset,true|nullable|date_format:Y-m-d']);
        $this->visits->override($request, $businessId, $visitId, ! empty($data['reset']) ? null : $data['overrideDate']);

        return response()->noContent();
    }
}
