<?php

namespace App\Modules\Commercial;

use Illuminate\Support\Facades\Http;

final class KavenegarReminderTransport implements ReminderTransport
{
    public function enabled(): bool
    {
        // This external transport is never available to local acceptance or SQLite.
        return app()->environment('production') && config('database.default') === 'pgsql'
            && ! config('pertime.local_test_auth') && (bool) config('pertime.kavenegar_reminder_enabled')
            && preg_match('/^[A-Za-z0-9]{1,256}$/D', (string) config('pertime.kavenegar_api_key'))
            && preg_match('/^[0-9]{4,20}$/D', (string) config('pertime.kavenegar_sender'))
            && preg_match('/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$/D', (string) config('pertime.sms_cutover_utc'));
    }

    private function request(string $action, array $fields): ?array
    {
        if (! $this->enabled()) {
            return null;
        }
        try {
            $response = Http::asForm()->acceptJson()->connectTimeout(4)->timeout(10)->withoutRedirecting()
                ->post('https://api.kavenegar.com/v1/'.config('pertime.kavenegar_api_key').'/'.$action, $fields);
            if (! $response->successful() || strlen($response->body()) > 65536) {
                return null;
            }
            $json = $response->json();
            if (($json['return']['status'] ?? null) !== 200) {
                return null;
            }
            $entries = $json['entries'] ?? null;
            $row = is_array($entries) && array_is_list($entries) && count($entries) === 1 ? $entries[0] : $entries;

            return is_array($row) ? $row : null;
        } catch (\Throwable) {
            return null;
        } // Any ambiguity stays held. Do not retry or log provider URI/body.
    }

    public function send(string $mobile, string $message, int $localId): ?int
    {
        $row = $this->request('sms/send.json/', ['receptor' => $mobile, 'sender' => config('pertime.kavenegar_sender'), 'message' => $message, 'localid' => (string) $localId]);
        $id = $row['messageid'] ?? null;

        return is_int($id) && $id > 0 ? $id : null;
    }

    public function lookup(int $localId): ?array
    {
        $row = $this->request('sms/statuslocalmessageid.json', ['localid' => (string) $localId]);
        if (! $row || ! is_scalar($row['localid'] ?? null) || (string) $row['localid'] !== (string) $localId || ! is_int($row['status'] ?? null) || $row['status'] < 0 || $row['status'] > 1000) {
            return null;
        }
        $id = $row['messageid'] ?? null;

        return ['status' => $row['status'], 'providerId' => is_int($id) && $id > 0 ? $id : null];
    }
}
