<?php

namespace App\Modules\Notifications;

interface PushTransport
{
    public function publicKey(): ?string;

    /** accepted, expired, unknown; uncertainty never results in a blind resend. */
    public function send(array $destination): string;
}
