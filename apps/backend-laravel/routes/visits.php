<?php

use App\Modules\Visits\VisitController;
use Illuminate\Support\Facades\Route;

Route::prefix('v1/operations/provider')->middleware(['api.security', 'panel:provider'])->group(function () {
    Route::get('businesses/{businessId}/customer-visits', [VisitController::class, 'history']);
    Route::post('businesses/{businessId}/customer-visits', [VisitController::class, 'create']);
    Route::get('businesses/{businessId}/visits', [VisitController::class, 'history']);
    Route::post('businesses/{businessId}/visits', [VisitController::class, 'create']);
    Route::get('businesses/{businessId}/recurring', [VisitController::class, 'recurring']);
});
Route::prefix('v1/operations/customer')->middleware(['api.security', 'panel:customer'])->group(function () {
    Route::get('recurring', [VisitController::class, 'recurring']);
    Route::get('businesses/{businessId}/recurring', [VisitController::class, 'recurring']);
    Route::get('businesses/{businessId}/visit-history', [VisitController::class, 'history']);
    Route::get('businesses/{businessId}/visits', [VisitController::class, 'history']);
    Route::get('businesses/{businessId}/preferences', [VisitController::class, 'preferences']);
    Route::post('businesses/{businessId}/preferences', [VisitController::class, 'savePreferences']);
    Route::post('businesses/{businessId}/reminder-enabled', [VisitController::class, 'mute']);
    Route::post('businesses/{businessId}/visits/{visitId}/due-date', [VisitController::class, 'override']);
});
