<?php

namespace App\Modules\Notifications\Domain;

final class PushDestination
{
    private const HOSTS = ['fcm.googleapis.com', 'updates.push.services.mozilla.com', 'web.push.apple.com'];

    public static function valid(array $input): bool
    {
        $endpoint = $input['endpoint'] ?? null;
        $public = $input['publicKey'] ?? null;
        $auth = $input['authSecret'] ?? null;
        if (! is_string($endpoint) || strlen($endpoint) > 2048 || ! is_string($public) || ! is_string($auth)) {
            return false;
        }
        $parts = parse_url($endpoint);
        if (! $parts || ($parts['scheme'] ?? '') !== 'https' || ! in_array(strtolower($parts['host'] ?? ''), self::HOSTS, true)
            || isset($parts['user'], $parts['pass']) || isset($parts['user']) || isset($parts['pass']) || isset($parts['fragment']) || isset($parts['query'])
            || ($parts['port'] ?? 443) !== 443 || strlen($parts['path'] ?? '') < 2 || preg_match('/[\x00-\x20\\\\]/', $endpoint)) {
            return false;
        }
        if (! preg_match('/^[A-Za-z0-9_-]{87}$/D', $public) || ! preg_match('/^[A-Za-z0-9_-]{22}$/D', $auth)) {
            return false;
        }
        $point = base64_decode(strtr($public, '-_', '+/').'=', true);
        $secret = base64_decode(strtr($auth, '-_', '+/').'==', true);
        if (! is_string($point) || strlen($point) !== 65 || $point[0] !== "\x04" || ! is_string($secret) || strlen($secret) !== 16) {
            return false;
        }
        // DER SubjectPublicKeyInfo for an uncompressed P-256 point, validated by OpenSSL.
        $der = hex2bin('3059301306072a8648ce3d020106082a8648ce3d030107034200').$point;

        return openssl_pkey_get_public("-----BEGIN PUBLIC KEY-----\n".chunk_split(base64_encode($der), 64, "\n")."-----END PUBLIC KEY-----\n") !== false;
    }
}
