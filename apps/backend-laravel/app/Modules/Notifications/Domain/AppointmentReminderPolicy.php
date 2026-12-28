<?php

namespace App\Modules\Notifications\Domain;

use App\Modules\Visits\Domain\ServiceRecurrence;
use DateTimeImmutable;

final readonly class AppointmentReminderPolicy
{
    public function __construct(public bool $enabled, public int $amount, public string $unit, public bool $smsEnabled = false, public bool $pushEnabled = false) {}

    public function valid(): bool
    {
        return (($this->unit === 'days' && $this->amount >= 1 && $this->amount <= 30) || ($this->unit === 'hours' && $this->amount >= 1 && $this->amount <= 720))
            && ($this->enabled || (! $this->smsEnabled && ! $this->pushEnabled));
    }

    public function due(string $date, string $time, DateTimeImmutable $now): bool
    {
        $appointment = ServiceRecurrence::localInstant($date, $time);
        if (! $this->valid() || ! $this->enabled || ! $appointment || $now >= $appointment) {
            return false;
        }
        $threshold = $appointment->modify("-{$this->amount} {$this->unit}");

        return $now >= $threshold;
    }

    public function data(): array
    {
        return ['enabled' => $this->enabled, 'amount' => $this->amount, 'unit' => $this->unit, 'smsEnabled' => $this->smsEnabled, 'pushEnabled' => $this->pushEnabled];
    }
}
