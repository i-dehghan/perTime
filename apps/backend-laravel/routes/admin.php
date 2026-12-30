<?php

use App\Modules\Admin\AdminController;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\Route;

Route::prefix('v1/operations/admin')->middleware(['api.security', 'panel:admin'])->group(function () {
    Route::get('summary', [AdminController::class, 'summary']);
    Route::get('records/{kind}', [AdminController::class, 'records']);
    foreach (['users', 'services', 'visits', 'bookings', 'notifications'] as $kind) {
        Route::get($kind, fn (Request $r, AdminController $c) => $c->records($r, $kind));
    }
    Route::post('services/{id}', [AdminController::class, 'reviseService'])->whereNumber('id');
    Route::get('businesses', [AdminController::class, 'businesses']);
    Route::post('businesses/{id?}', [AdminController::class, 'saveBusiness']);
    Route::get('categories', [AdminController::class, 'categories']);
    Route::post('categories/{id?}', [AdminController::class, 'saveCategory']);
    Route::get('fields', [AdminController::class, 'fields']);
    Route::post('fields/{id?}', [AdminController::class, 'saveField']);
    Route::get('reminder-default', [AdminController::class, 'reminderDefault']);
    Route::post('reminder-default', [AdminController::class, 'saveReminderDefault']);
});
Route::prefix('v1/operations/provider')->middleware(['api.security', 'panel:provider'])->group(function () {
    Route::get('categories/{categoryId}/fields', [AdminController::class, 'categoryFields']);
    Route::get('businesses/{businessId}/services/{serviceId}/fields', [AdminController::class, 'providerFields']);
    Route::post('businesses/{businessId}/services/{serviceId}/fields/{id?}', [AdminController::class, 'providerSaveField']);
});
