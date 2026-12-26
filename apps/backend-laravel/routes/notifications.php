<?php

use App\Modules\Notifications\NotificationController;
use Illuminate\Support\Facades\Route;

foreach (['customer', 'provider'] as $role) {
    Route::prefix('v1/operations/'.$role.'/notifications')->middleware(['api.security', 'panel:'.$role])->group(function () {
        Route::get('', [NotificationController::class, 'index']);
        Route::get('unread-count', [NotificationController::class, 'unread']);
        Route::post('{id}/read', [NotificationController::class, 'read']);
    });
}
