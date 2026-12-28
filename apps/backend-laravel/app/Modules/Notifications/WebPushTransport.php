<?php

namespace App\Modules\Notifications;

use App\Modules\Notifications\Domain\PushDestination;
use GuzzleHttp\Client;
use GuzzleHttp\Psr7\HttpFactory;
use Minishlink\WebPush\Subscription;
use Minishlink\WebPush\VAPID;
use Minishlink\WebPush\WebPush;

final class WebPushTransport implements PushTransport
{
    private function settings(): ?array
    {
        if (! app()->environment('production') || config('database.default') !== 'pgsql' || ! config('pertime.push_enabled') || config('pertime.local_test_auth')) {
            return null;
        }
        $value = ['subject' => config('pertime.push_subject'), 'publicKey' => config('pertime.push_public_key'), 'privateKey' => config('pertime.push_private_key')];
        if (! preg_match('/^(mailto:|https:\/\/)[^\s]+$/D', (string) $value['subject']) || ! preg_match('/^[A-Za-z0-9_-]{87}$/D', (string) $value['publicKey']) || ! preg_match('/^[A-Za-z0-9_-]{43}$/D', (string) $value['privateKey'])) {
            return null;
        }
        try {
            VAPID::validate($value);

            return $value;
        } catch (\Throwable) {
            return null;
        }
    }

    public function publicKey(): ?string
    {
        return $this->settings()['publicKey'] ?? null;
    }

    public function send(array $destination): string
    {
        if (! PushDestination::valid($destination) || ! ($settings = $this->settings())) {
            return 'unknown';
        }
        try {
            // Fixed destination allowlist, HTTPS certificate validation and no redirects.
            $client = new Client(['allow_redirects' => false, 'connect_timeout' => 4, 'timeout' => 10, 'http_errors' => false, 'verify' => true]);
            $factory = new HttpFactory;
            $sender = new WebPush(['VAPID' => $settings], ['TTL' => 120], $client, $factory, $factory);
            $result = $sender->sendOneNotification(Subscription::create(['endpoint' => $destination['endpoint'], 'publicKey' => $destination['publicKey'],
                'authToken' => $destination['authSecret'], 'contentEncoding' => 'aes128gcm']), json_encode(['title' => 'پرتایم', 'body' => 'زمان یکی از نوبت‌های شما نزدیک است. برای جزئیات وارد حساب شوید.'], JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR));

            return $result->isSuccess() ? 'accepted' : ($result->isSubscriptionExpired() ? 'expired' : 'unknown');
        } catch (\Throwable) {
            // Never disclose the endpoint, subscription encryption key, VAPID secret, response body or transport exception.
            return 'unknown';
        }
    }
}
