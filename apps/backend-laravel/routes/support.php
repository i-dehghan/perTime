<?php

use App\Modules\Support\TicketController;
use Illuminate\Support\Facades\Route;

foreach (['customer', 'provider', 'admin'] as $role) {
    Route::prefix('v1/operations/'.$role.'/support')->middleware(['api.security', 'panel:'.$role])->group(function () use ($role) {
        Route::get('', [TicketController::class, 'index']);
        Route::get('{id}', [TicketController::class, 'detail']);
        if ($role !== 'admin') {
            Route::post('', [TicketController::class, 'create']);
        }
        Route::post('{id}/messages', [TicketController::class, 'reply']);
        Route::post('{id}/status', [TicketController::class, 'status']);
    });
}
