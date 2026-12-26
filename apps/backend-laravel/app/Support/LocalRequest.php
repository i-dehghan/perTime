<?php

namespace App\Support;

use Illuminate\Http\Request;

final class LocalRequest
{
    public static function isLoopback(Request $r): bool
    {
        if (! app()->environment('local', 'testing')) {
            return false;
        }
        if (! in_array($r->ip(), ['127.0.0.1', '::1', '::ffff:127.0.0.1'], true)) {
            return false;
        }
        if (! in_array($r->getHost(), ['localhost', '127.0.0.1', '::1', '[::1]'], true)) {
            return false;
        }
        $forwarded = $r->header('X-Forwarded-For');
        if ($forwarded && ! in_array(trim($forwarded), ['127.0.0.1', '::1'], true)) {
            return false;
        }

        return ! $r->header('Forwarded');
    }

    public static function allows(Request $r): bool
    {
        return self::isLoopback($r) && (bool) config('pertime.local_test_auth');
    }

    public static function allowsOtpFixture(Request $r): bool
    {
        return self::allows($r) && ! config('pertime.kavenegar_otp_enabled');
    }

    public static function allowsPaymentSandbox(Request $r): bool
    {
        return self::isLoopback($r) && (config('pertime.local_payment_sandbox') || config('pertime.local_test_auth'));
    }
}
