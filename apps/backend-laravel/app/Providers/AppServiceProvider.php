<?php

namespace App\Providers;

use App\Modules\Commercial\KavenegarReminderTransport;
use App\Modules\Commercial\ReminderTransport;
use App\Modules\Notifications\PushTransport;
use App\Modules\Notifications\WebPushTransport;
use App\Support\LocalRequest;
use Illuminate\Cache\RateLimiting\Limit;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\RateLimiter;
use Illuminate\Support\ServiceProvider;

class AppServiceProvider extends ServiceProvider
{
    /**
     * Register any application services.
     */
    public function register(): void
    {
        $this->app->bind(ReminderTransport::class, KavenegarReminderTransport::class);
        $this->app->bind(PushTransport::class, WebPushTransport::class);
    }

    /**
     * Bootstrap any application services.
     */
    public function boot(): void
    {
        foreach (['mobile-format' => 30, 'otp-request' => 12, 'otp-verify' => 30, 'customer-register' => 30, 'provider-register' => 30, 'admin-login' => 5] as $name => $maximum) {
            RateLimiter::for($name, function (Request $request) use ($name, $maximum) {
                if ($name !== 'admin-login' && LocalRequest::allowsOtpFixture($request)) {
                    return Limit::none();
                }

                return Limit::perMinute($maximum)->by($name.'|'.$request->ip());
            });
        }
    }
}
