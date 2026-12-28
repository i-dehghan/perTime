<?php

namespace App\Modules\Scheduling\Domain;

use DateTimeImmutable;
use DateTimeZone;

final readonly class RecentBookingWindow
{
    public string $from;

    public string $through;

    public function __construct(DateTimeImmutable $clock)
    {
        $today = $clock->setTimezone(new DateTimeZone('Asia/Tehran'));
        $this->through = $today->format('Y-m-d');
        $this->from = $today->modify('-6 days')->format('Y-m-d');
    }
}
