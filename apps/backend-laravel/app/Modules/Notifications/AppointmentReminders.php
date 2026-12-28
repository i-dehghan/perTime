<?php

namespace App\Modules\Notifications;

use App\Modules\Notifications\Domain\AppointmentReminderPolicy;
use App\Modules\Visits\Domain\ServiceRecurrence;
use App\Support\Actor;
use Illuminate\Database\Query\Builder;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class AppointmentReminders
{
    public function policy(?object $p): AppointmentReminderPolicy
    {
        return $p ? new AppointmentReminderPolicy((bool) $p->enabled, (int) $p->amount, $p->unit, (bool) $p->sms_enabled, (bool) $p->push_enabled)
            : new AppointmentReminderPolicy(false, 3, 'days');
    }

    public function read(Request $r, int $business, int $booking): array
    {
        Actor::business($r, $business);
        abort_unless(DB::table('bookings')->where(['id' => $booking, 'business_id' => $business, 'customer_id' => Actor::id($r)])->exists(), 404);

        return $this->policy(DB::table('appointment_reminders')->where('booking_id', $booking)->first())->data();
    }

    public function save(Request $r, int $business, int $booking, AppointmentReminderPolicy $policy): void
    {
        abort_unless($policy->valid(), 422);
        DB::transaction(function () use ($r, $business, $booking, $policy) {
            Actor::business($r, $business, true);
            $account = Actor::id($r);
            abort_unless(DB::table('accounts')->where('id', $account)->where('active', true)->lockForUpdate()->first(), 404);
            Actor::business($r, $business);
            $row = DB::table('bookings')->where(['id' => $booking, 'business_id' => $business, 'customer_id' => $account])->lockForUpdate()->first() ?? abort(404);
            $instant = ServiceRecurrence::localInstant($row->date, $row->start_time);
            abort_unless(in_array($row->status, ['pending', 'accepted'], true) && $instant && $instant > now(), 409);
            DB::table('appointment_reminders')->upsert([[
                'booking_id' => $booking, 'enabled' => $policy->enabled, 'amount' => $policy->amount, 'unit' => $policy->unit,
                'sms_enabled' => $policy->smsEnabled, 'push_enabled' => $policy->pushEnabled, 'created_at' => now(), 'updated_at' => now(),
            ]], ['booking_id'], ['enabled', 'amount', 'unit', 'sms_enabled', 'push_enabled', 'updated_at']);
        }, 3);
    }

    private function currentBookings(): Builder
    {
        $today = now('Asia/Tehran')->startOfDay();

        return DB::table('bookings as bk')->join('appointment_reminders as p', 'p.booking_id', '=', 'bk.id')
            ->join('businesses as b', 'b.id', '=', 'bk.business_id')->join('accounts as a', 'a.id', '=', 'bk.customer_id')
            ->join('relationships as rel', fn ($j) => $j->on('rel.business_id', '=', 'bk.business_id')->on('rel.customer_id', '=', 'bk.customer_id'))
            ->where('p.enabled', true)->where('bk.status', 'accepted')->where('a.active', true)->where('b.active', true)
            ->where('rel.state', 'granted')->where('rel.is_muted', false)
            ->whereBetween('bk.date', [$today->toDateString(), $today->copy()->addDays(31)->toDateString()]);
    }

    /** Recheck status, exact booked time, consent and lead after any edits or cancellation. */
    public function eligible(string $channel): Builder
    {
        return $this->currentBookings()->join('appointment_reminder_dispatches as d', fn ($j) => $j->on('d.booking_id', '=', 'bk.id')->on('d.date', '=', 'bk.date')->on('d.start_time', '=', 'bk.start_time'))
            ->where($channel === 'sms' ? 'p.sms_enabled' : 'p.push_enabled', true)
            ->select('d.id', 'd.created_at', 'bk.business_id', 'bk.customer_id', 'bk.date', 'bk.start_time', 'p.enabled', 'p.amount', 'p.unit', 'p.sms_enabled', 'p.push_enabled', 'a.mobile', 'b.name as business_name');
    }

    public function current(int $dispatch, string $channel): ?object
    {
        $row = $this->eligible($channel)->where('d.id', $dispatch)->first();

        return $row && $this->policy($row)->due($row->date, $row->start_time, now()->toDateTimeImmutable()) ? $row : null;
    }

    public function generate(): int
    {
        $created = 0;
        $this->currentBookings()->select('bk.id', 'bk.business_id', 'bk.customer_id')->chunkById(100, function ($rows) use (&$created) {
            foreach ($rows as $candidate) {
                $created += DB::transaction(function () use ($candidate) {
                    DB::table('businesses')->where('id', $candidate->business_id)->lockForUpdate()->first();
                    DB::table('accounts')->where('id', $candidate->customer_id)->lockForUpdate()->first();
                    $row = $this->currentBookings()->where('bk.id', $candidate->id)
                        ->first(['bk.id', 'bk.date', 'bk.start_time', 'bk.customer_id', 'p.enabled', 'p.amount', 'p.unit', 'p.sms_enabled', 'p.push_enabled']);
                    if (! $row || ! $this->policy($row)->due($row->date, $row->start_time, now()->toDateTimeImmutable())) {
                        return 0;
                    }
                    $created = DB::table('appointment_reminder_dispatches')->insertOrIgnore(['booking_id' => $row->id, 'date' => $row->date, 'start_time' => $row->start_time, 'created_at' => now(), 'updated_at' => now()]);
                    if ($created) {
                        Actor::notify((int) $row->customer_id, 'customer', 'appointment_due', 'یادآوری نوبت', 'زمان نوبت شما در ساعت '.$row->start_time.' نزدیک است.');
                    }

                    return $created;
                }, 3);
            }
        }, 'bk.id', 'id');

        return $created;
    }
}
