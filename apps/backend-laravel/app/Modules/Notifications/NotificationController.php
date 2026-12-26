<?php

namespace App\Modules\Notifications;

use App\Support\Actor;
use App\Support\Pagination;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class NotificationController
{
    private function own(Request $request)
    {
        return DB::table('notifications')->where(['account_id' => Actor::id($request), 'role' => Actor::role($request)]);
    }

    public function index(Request $request)
    {
        return response()->json(Pagination::apply($this->own($request)->orderByDesc('id'), $request)->get()->map(static fn ($n) => [
            'id' => (string) $n->id, 'kind' => $n->kind, 'title' => $n->title, 'message' => $n->body,
            'createdUtc' => $n->created_at, 'readUtc' => $n->read_at, 'isRead' => $n->read_at !== null,
        ]));
    }

    public function unread(Request $request)
    {
        return ['count' => $this->own($request)->whereNull('read_at')->count()];
    }

    public function read(Request $request, int $id)
    {
        $q = $this->own($request)->where('id', $id);
        abort_unless((clone $q)->exists(), 404);
        $q->whereNull('read_at')->update(['read_at' => now(), 'updated_at' => now()]);

        return response()->noContent();
    }
}
