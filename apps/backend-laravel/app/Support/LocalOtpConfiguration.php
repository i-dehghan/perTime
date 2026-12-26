<?php

namespace App\Support;

final class LocalOtpConfiguration
{
    /** No local private file may influence test, staging or production environments. */
    public static function read(string $path, string $environment): array
    {
        if ($environment !== 'local' || ! is_file($path)) {
            return [];
        }

        try {
            $raw = file_get_contents($path, false, null, 0, 16385);
            if (! is_string($raw) || strlen($raw) > 16384) {
                throw new \RuntimeException;
            }
            $data = json_decode($raw, true, 16, JSON_THROW_ON_ERROR);
            $otp = $data['otp'] ?? null;
            if (! is_array($otp) || ! is_bool($otp['enabled'] ?? null)) {
                throw new \RuntimeException;
            }
            if (! $otp['enabled']) {
                // Explicitly disable real delivery; fixture mode still requires its own opt-in.
                return ['kavenegar_otp_enabled' => false];
            }
            $key = $otp['apiKey'] ?? null;
            $signing = $otp['signingKey'] ?? null;
            $mode = $otp['mode'] ?? 'send';
            $sender = $otp['sender'] ?? '';
            $template = $otp['template'] ?? '';
            if (! is_string($key) || ! preg_match('/^[A-Za-z0-9]{1,256}$/D', $key)
                || ! is_string($signing) || strlen($signing) < 64 || strlen($signing) > 1024
                || ! in_array($mode, ['send', 'verify'], true)
                || ! is_string($sender) || ($sender !== '' && ! preg_match('/^[0-9]{1,30}$/D', $sender))
                || ! is_string($template) || ($mode === 'verify' && ! preg_match('/^[A-Za-z0-9_-]{1,100}$/D', $template))) {
                throw new \RuntimeException;
            }

            return [
                'kavenegar_otp_enabled' => true,
                'kavenegar_api_key' => $key,
                'kavenegar_otp_mode' => $mode,
                'kavenegar_otp_sender' => $sender,
                'kavenegar_template' => $template,
                'otp_key' => $signing,
            ];
        } catch (\Throwable) {
            // Do not expose file contents, keys or parser exception details.
            throw new \RuntimeException('Local OTP configuration is invalid.');
        }
    }
}
