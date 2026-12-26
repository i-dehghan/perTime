<?php

namespace App\Modules\Support;

use Illuminate\Http\Request;

final class TicketController
{
    public function __construct(private readonly TicketService $tickets) {}

    public function index(Request $r)
    {
        return $this->tickets->index($r);
    }

    public function detail(Request $r, int $id)
    {
        return $this->tickets->detail($r, $id);
    }

    public function create(Request $r)
    {
        $d = $r->validate(['requestId' => 'required|uuid', 'subject' => 'required|string|max:160', 'body' => 'required|string|max:4000', 'businessId' => 'nullable|integer|min:1']);

        return ['id' => $this->tickets->create($r, $d)];
    }

    public function reply(Request $r, int $id)
    {
        $d = $r->validate(['requestId' => 'required|uuid', 'body' => 'required|string|max:4000']);

        return ['id' => $this->tickets->reply($r, $id, $d)];
    }

    public function status(Request $r, int $id)
    {
        $d = $r->validate(['state' => 'required|in:in_progress,resolved,closed']);
        $this->tickets->status($r, $id, $d['state']);

        return response()->noContent();
    }
}
