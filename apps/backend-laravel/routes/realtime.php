<?php

use App\Modules\Notifications\Realtime\BookingRevisionController;
use Illuminate\Support\Facades\Route;

foreach (['customer', 'provider'] as $role) {
    Route::get("v1/realtime/$role/revision", BookingRevisionController::class)
        ->middleware(['api.security', 'panel:'.$role]);
}
