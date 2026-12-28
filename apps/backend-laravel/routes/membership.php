<?php

use App\Modules\Membership\MembershipController as C;
use Illuminate\Support\Facades\Route;

Route::prefix('v1/operations/customer')->middleware(['api.security', 'panel:customer'])->controller(C::class)->group(function () {
    Route::get('relationships', 'customerRequests');
    Route::post('relationships/request', 'customerRequest')->middleware('throttle:30,1');
    Route::post('relationships/{id}/decision', 'decide')->whereNumber('id');
    Route::post('relationships/qr/redeem', 'redeemInvite')->middleware('throttle:30,1');
    Route::post('businesses/{businessId}/check-in/issue', 'checkIn')->whereNumber('businessId')->middleware('throttle:30,1');
});
Route::prefix('v1/operations/provider/businesses/{businessId}')->whereNumber('businessId')->middleware(['api.security', 'panel:provider'])->controller(C::class)->group(function () {
    Route::get('relationships', 'providerRequests');
    Route::post('relationships', 'request')->middleware('throttle:30,1');
    Route::post('relationships/{id}/decision', 'providerDecide')->whereNumber('id');
    Route::post('relationships/qr/issue', 'invite')->middleware('throttle:30,1');
    Route::post('check-in/redeem', 'redeemCheckIn')->middleware('throttle:30,1');
});
