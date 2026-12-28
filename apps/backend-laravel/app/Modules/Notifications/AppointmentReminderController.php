<?php

namespace App\Modules\Notifications;

use App\Modules\Notifications\Domain\AppointmentReminderPolicy;
use Illuminate\Http\Request;

final readonly class AppointmentReminderController
{
    public function __construct(private AppointmentReminders $reminders) {}

    public function read(Request $request, int $businessId, int $bookingId): array
    {
        return $this->reminders->read($request, $businessId, $bookingId);
    }

    public function save(Request $request, int $businessId, int $bookingId)
    {
        $data = $request->validate(['enabled' => 'required|boolean', 'amount' => 'required|integer|between:1,720', 'unit' => 'required|in:hours,days',
            'smsEnabled' => 'required|boolean', 'pushEnabled' => 'required|boolean']);
        $this->reminders->save($request, $businessId, $bookingId, new AppointmentReminderPolicy((bool) $data['enabled'], (int) $data['amount'], $data['unit'], (bool) $data['smsEnabled'], (bool) $data['pushEnabled']));

        return response()->noContent();
    }
}
