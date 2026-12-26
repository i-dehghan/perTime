<?php

use App\Modules\Scheduling\BookingController as C;
use Illuminate\Support\Facades\Route;

Route::prefix('v1/operations/customer/businesses/{businessId}')->whereNumber('businessId')->middleware(['api.security', 'panel:customer'])->controller(C::class)->group(function () {
    Route::get('booking-options', 'options');
    Route::get('booking-availability', 'availability');
    Route::get('bookings', 'listing');
    Route::get('capacity-watches', 'watches');
    Route::post('capacity-watches', 'watch');
    Route::post('capacity-watches/{id}/stop', 'stopWatch')->whereNumber('id');
    Route::post('bookings', 'create');
    Route::post('bookings/{id}/reschedule', 'reschedule')->whereNumber('id');
    Route::post('bookings/{id}/cancel', 'cancel')->whereNumber('id');
});
Route::prefix('v1/operations/provider/businesses/{businessId}')->whereNumber('businessId')->middleware(['api.security', 'panel:provider'])->controller(C::class)->group(function () {
    Route::get('bookings', 'listing');
    Route::post('bookings/{id}/status', 'status')->whereNumber('id');
    Route::get('work-schedule', 'schedule');
    Route::post('work-schedule', 'saveSchedule');
    Route::post('booking-capacity', 'capacity');
});
