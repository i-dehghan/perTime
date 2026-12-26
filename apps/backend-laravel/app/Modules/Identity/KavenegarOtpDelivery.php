<?php

namespace App\Modules\Identity;

use Illuminate\Support\Facades\Http;

final class KavenegarOtpDelivery
{
    public function enabled(): bool
    {
        if (! config('pertime.kavenegar_otp_enabled') || ! is_string(config('pertime.otp_key'))
            || strlen(config('pertime.otp_key')) < 32
            || ! preg_match('/^[A-Za-z0-9]{1,256}$/D', (string) config('pertime.kavenegar_api_key'))) {
            return false;
        }
        $mode = config('pertime.kavenegar_otp_mode');
        $sender = (string) config('pertime.kavenegar_otp_sender');

        return $mode === 'send'
            ? ($sender === '' || (bool) preg_match('/^[0-9]{1,30}$/D', $sender))
            : ($mode === 'verify' && (bool) preg_match('/^[A-Za-z0-9_-]{1,100}$/D', (string) config('pertime.kavenegar_template')));
    }

    public function send(string $mobile, string $code): bool
    {
        if (! $this->enabled() || ! preg_match('/^[0-9]{4}$/D', $code)) {
            return false;
        }
        if (config('pertime.kavenegar_otp_mode') === 'verify') {
            $endpoint = 'verify/lookup.json/';
            $values = ['receptor' => $mobile, 'token' => $code, 'template' => config('pertime.kavenegar_template'), 'type' => 'sms'];
        } else {
            // The account's default sender is used when no sender is explicitly configured.
            $endpoint = 'sms/send.json/';
            $values = ['receptor' => $mobile, 'message' => "کد ورود به پرتایم: $code\nاین کد را در اختیار دیگران قرار ندهید."];
            if ($sender = config('pertime.kavenegar_otp_sender')) {
                $values['sender'] = $sender;
            }
        }
        // API key is required in Kavenegar's URL. Never log response, URI, body, or destination.
        // Exactly one request: no fallback to another mode after a failure or unknown outcome.
        try {
            $response = Http::asForm()->acceptJson()->connectTimeout(4)->timeout(10)->withoutRedirecting()
                ->post('https://api.kavenegar.com/v1/'.config('pertime.kavenegar_api_key').'/'.$endpoint, $values);
            if (! $response->successful() || strlen($response->body()) > 65536) {
                return false;
            }
            $value = $response->json();
            if (($value['return']['status'] ?? null) !== 200) {
                return false;
            }
            $entries = $value['entries'] ?? null;
            $entry = is_array($entries) && array_is_list($entries) && count($entries) === 1 ? $entries[0] : $entries;

            return is_array($entry) && is_int($entry['messageid'] ?? null) && $entry['messageid'] > 0;
        } catch (\Throwable) {
            return false;
        }
    }
}
