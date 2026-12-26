<?php

namespace App\Support;

use Illuminate\Http\Request;

final class LocalRequest
{
    public static function allows(Request $r): bool
    {
        if (! app()->environment('local', 'testing') || ! config('pertime.local_test_auth')) {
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
}
