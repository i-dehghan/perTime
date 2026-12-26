<?php

use App\Modules\Scheduling\CapacityService;
use Illuminate\Support\Facades\Artisan;
use Illuminate\Support\Facades\Schedule;

Artisan::command('pertime:capacity-alerts', function () {
    $count = app(CapacityService::class)->generate();
    $this->info("Capacity notifications created: $count");

    return 0;
})->purpose('Generate opt-in one-shot capacity notifications without holding or booking slots');
Schedule::command('pertime:capacity-alerts')->everyMinute()->withoutOverlapping();
