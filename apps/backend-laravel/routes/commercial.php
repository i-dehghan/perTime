<?php

use App\Modules\Commercial\CommercialController;
use Illuminate\Support\Facades\Route;

foreach (['admin', 'provider'] as $role) {
    Route::prefix('v1/operations/'.$role)->middleware(['api.security', 'panel:'.$role])->group(function () use ($role) {
        Route::get('plans', [CommercialController::class, 'plans']);
        Route::get('businesses/{id}/subscriptions', [CommercialController::class, 'subscriptions']);
        Route::get('businesses/{id}/sms-wallet', [CommercialController::class, 'wallet']);
        Route::get('businesses/{id}/payments', [CommercialController::class, 'payments']);
        Route::get('sms-tariff', [CommercialController::class, 'tariff']);
        if ($role === 'admin') {
            Route::get('subscription-businesses', [CommercialController::class, 'subscriptionBusinesses']);
            Route::post('plans/{id?}', [CommercialController::class, 'savePlan']);
            Route::post('sms-tariff', [CommercialController::class, 'saveTariff']);
            Route::get('financial-report', [CommercialController::class, 'report']);
            // Verified-only policy: no manually granted subscriptions or wallet credits.
        } else {
            Route::get('payment-capabilities', [CommercialController::class, 'capabilities']);
            Route::post('businesses/{id}/payment-checkout', [CommercialController::class, 'issue']);
            Route::get('payment-checkout/{id}', [CommercialController::class, 'checkout']);
            Route::post('payment-checkout/{id}/decision', [CommercialController::class, 'decide']);
        }
    });
}
