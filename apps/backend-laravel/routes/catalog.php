<?php

use App\Modules\Catalog\CatalogController as C;
use Illuminate\Support\Facades\Route;

Route::prefix('v1/operations/customer')->middleware(['api.security', 'panel:customer'])->controller(C::class)->group(function () {
    Route::get('explore', 'explore');
    Route::get('explore/{businessId}', 'publicProfile')->whereNumber('businessId');
    Route::get('businesses', 'businesses');
    Route::post('businesses/{businessId}/saved', 'saved')->whereNumber('businessId');
    Route::get('businesses/{businessId}/photo', 'photo')->whereNumber('businessId');
});
Route::prefix('v1/operations/provider')->middleware(['api.security', 'panel:provider'])->controller(C::class)->group(function () {
    Route::get('businesses', 'businesses');
    Route::get('categories', 'categories');
    Route::post('businesses/profile', 'saveProfile');
    Route::prefix('businesses/{businessId}')->whereNumber('businessId')->group(function () {
        Route::get('profile', 'profile');
        Route::post('category', 'category');
        Route::get('services', 'services');
        Route::get('service-catalog', 'serviceCatalog');
        Route::post('services', 'saveService');
        Route::post('services/{serviceId}', 'saveService')->whereNumber('serviceId');
        Route::post('services/{serviceId}/active', 'serviceActive')->whereNumber('serviceId');
        Route::get('customers', 'customers');
        Route::get('photo', 'photo');
        Route::post('photo', 'uploadPhoto');
        Route::delete('photo', 'removePhoto');
    });
});
