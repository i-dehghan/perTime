<?php

use App\Modules\Identity\IdentityController;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Route;

Route::prefix('v1')->middleware('api.security')->group(function () {
    Route::get('/status', function () {
        try {
            DB::table('accounts')->limit(1)->exists();

            return ['ready' => true, 'workspace' => false, 'backend' => 'laravel'];
        } catch (Throwable) {
            return response()->json(['ready' => false, 'workspace' => false], 503);
        }
    });
    Route::prefix('identity')->controller(IdentityController::class)->group(function () {
        Route::get('access-mode', 'mode');
        Route::post('mobile-format', 'mobile')->middleware('throttle:mobile-format');
        Route::post('otp/request', 'issue')->middleware('throttle:otp-request');
        Route::post('otp/verify', 'verify')->middleware('throttle:otp-verify');
        Route::post('customer/register', 'registerCustomer')->middleware('throttle:customer-register');
        Route::post('provider/register', 'registerProvider')->middleware('throttle:provider-register');
        Route::post('admin/login', 'admin')->middleware('throttle:admin-login');
        Route::get('me', 'me')->middleware('panel');
        Route::post('logout', 'logout')->middleware('panel');
    });
});
foreach (['catalog', 'membership', 'scheduling', 'visits', 'notifications', 'admin', 'support', 'commercial', 'realtime'] as $module) {
    if (is_file(__DIR__.'/'.$module.'.php')) {
        require __DIR__.'/'.$module.'.php';
    }
}
