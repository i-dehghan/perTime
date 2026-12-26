<?php

namespace App\Modules\Support;

use App\Support\Actor;
use App\Support\Pagination;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class TicketService
{
    private function scope(Request $r)
    {
        $q = DB::table('support_tickets');
        if (Actor::role($r) !== 'admin') {
            $q->where(['requester_id' => Actor::id($r), 'requester_role' => Actor::role($r)]);
        }

        return $q;
    }

    private function dto(object $t): array
    {
        return ['id' => (string) $t->id, 'subject' => $t->subject, 'status' => $t->status, 'requesterRole' => $t->requester_role,
            'businessId' => $t->business_id === null ? null : (string) $t->business_id, 'createdUtc' => $t->created_at, 'updatedUtc' => $t->updated_at];
    }

    public function index(Request $r): array
    {
        return Pagination::apply($this->scope($r)->orderByDesc('updated_at')->orderByDesc('id'), $r)->get()->map(fn ($t) => $this->dto($t))->all();
    }

    public function detail(Request $r, int $id): array
    {
        $ticket = $this->scope($r)->where('id', $id)->first() ?? abort(404);
        $messages = Pagination::apply(DB::table('support_messages')->where('ticket_id', $id)->orderBy('id'), $r, 100)
            ->get()->map(fn ($m) => ['id' => (string) $m->id, 'actorRole' => $m->actor_role, 'body' => $m->body, 'createdUtc' => $m->created_at])->all();

        return ['ticket' => $this->dto($ticket), 'messages' => $messages];
    }

    public function create(Request $r, array $d): string
    {
        $actor = Actor::id($r);
        $role = Actor::role($r);
        abort_if($role === 'admin', 403);
        if (! empty($d['businessId'])) {
            Actor::business($r, (int) $d['businessId']);
        }

        return DB::transaction(function () use ($d, $actor, $role) {
            DB::table('accounts')->where('id', $actor)->lockForUpdate()->first();
            $existing = DB::table('support_tickets')->where(['requester_id' => $actor, 'requester_role' => $role, 'request_id' => $d['requestId']])->first();
            if ($existing) {
                $message = DB::table('support_messages')->where('ticket_id', $existing->id)->orderBy('id')->first();
                abort_if($existing->subject !== trim($d['subject']) || $message?->body !== trim($d['body']) || ($existing->business_id ?? null) != ($d['businessId'] ?? null), 409);

                return (string) $existing->id;
            }
            $id = DB::table('support_tickets')->insertGetId(['requester_id' => $actor, 'requester_role' => $role, 'business_id' => $d['businessId'] ?? null,
                'request_id' => $d['requestId'], 'subject' => trim($d['subject']), 'status' => 'open', 'created_at' => now(), 'updated_at' => now()]);
            DB::table('support_messages')->insert(['ticket_id' => $id, 'actor_id' => $actor, 'actor_role' => $role, 'request_id' => $d['requestId'],
                'body' => trim($d['body']), 'created_at' => now(), 'updated_at' => now()]);

            return (string) $id;
        }, 3);
    }

    public function reply(Request $r, int $id, array $d): string
    {
        return DB::transaction(function () use ($r, $id, $d) {
            $ticket = $this->scope($r)->where('id', $id)->lockForUpdate()->first() ?? abort(404);
            $actor = Actor::id($r);
            $role = Actor::role($r);
            if ($m = DB::table('support_messages')->where(['ticket_id' => $id, 'request_id' => $d['requestId']])->first()) {
                abort_unless((int) $m->actor_id === $actor && $m->actor_role === $role && $m->body === trim($d['body']), 409);

                return (string) $m->id;
            }
            abort_if(in_array($ticket->status, ['closed', 'resolved'], true), 409);
            $mid = DB::table('support_messages')->insertGetId(['ticket_id' => $id, 'actor_id' => $actor, 'actor_role' => $role, 'request_id' => $d['requestId'], 'body' => trim($d['body']), 'created_at' => now(), 'updated_at' => now()]);
            DB::table('support_tickets')->where('id', $id)->update(['status' => $role === 'admin' && $ticket->status === 'open' ? 'in_progress' : $ticket->status, 'updated_at' => now()]);
            if ($role === 'admin') {
                Actor::notify((int) $ticket->requester_id, $ticket->requester_role, 'support_reply', 'پاسخ پشتیبانی', 'پاسخ جدید در تیکت شما ثبت شد.');
            }

            return (string) $mid;
        }, 3);
    }

    public function status(Request $r, int $id, string $state): void
    {
        abort_unless(Actor::role($r) === 'admin' || $state === 'closed', 403);
        DB::transaction(function () use ($r, $id, $state) {
            $ticket = $this->scope($r)->where('id', $id)->lockForUpdate()->first() ?? abort(404);
            if ($ticket->status === $state) {
                return;
            }
            abort_if($ticket->status === 'closed' || ($ticket->status === 'resolved' && $state !== 'closed'), 409);
            DB::table('support_tickets')->where('id', $id)->update(['status' => $state, 'updated_at' => now()]);
        }, 3);
    }
}
