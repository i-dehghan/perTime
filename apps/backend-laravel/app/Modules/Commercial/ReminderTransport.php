<?php

namespace App\Modules\Commercial;

interface ReminderTransport
{
    public function enabled(): bool;

    public function send(string $mobile, string $message, int $localId): ?int;

    public function lookup(int $localId): ?array;
}
