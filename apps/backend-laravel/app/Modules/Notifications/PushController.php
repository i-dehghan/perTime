<?php

namespace App\Modules\Notifications;

use Illuminate\Http\Request;

final readonly class PushController
{
    public function __construct(private AppointmentPush $push) {}

    public function configuration(): array
    {
        return $this->push->configuration();
    }

    public function subscribe(Request $r)
    {
        $this->push->subscribe($r, $r->validate(['endpoint' => 'required|string|max:2048', 'publicKey' => 'required|string|size:87', 'authSecret' => 'required|string|size:22']));

        return response()->noContent();
    }

    public function unsubscribe(Request $r)
    {
        $this->push->unsubscribe($r, $r->validate(['endpoint' => 'required|string|max:2048'])['endpoint']);

        return response()->noContent();
    }
}
