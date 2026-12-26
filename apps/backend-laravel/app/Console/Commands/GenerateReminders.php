<?php

namespace App\Console\Commands;

use App\Support\Actor;
use Carbon\CarbonImmutable;
use Illuminate\Console\Command;
use Illuminate\Support\Facades\DB;

final class GenerateReminders extends Command
{
    protected $signature = 'pertime:reminders';

    protected $description = 'Create idempotent internal reminders for latest, consent-scoped due visits. Never sends SMS.';

    public function handle(): int
    {
        $today = CarbonImmutable::now('Asia/Tehran')->startOfDay();
        $default = (int) (DB::table('platform_settings')->where('key', 'reminder_default')->value('value') ?? 3);
        $query = DB::table('visits as v')->join('services as s', 's.id', '=', 'v.service_id')
            ->join('businesses as b', 'b.id', '=', 'v.business_id')
            ->join('relationships as r', function ($join) {
                $join->on('r.business_id', '=', 'v.business_id')->on('r.customer_id', '=', 'v.customer_id')->where('r.state', 'granted');
            })
            ->leftJoin('reminder_preferences as p', function ($join) {
                $join->on('p.business_id', '=', 'v.business_id')->on('p.customer_id', '=', 'v.customer_id');
            })
            ->where('b.active', true)->where('s.active', true)->where('r.is_muted', false)
            ->where(fn ($q) => $q->whereNull('p.id')->orWhere('p.enabled', true))
            ->whereNotExists(fn ($q) => $q->selectRaw('1')->from('visits as next')->whereColumn('next.business_id', 'v.business_id')->whereColumn('next.customer_id', 'v.customer_id')->whereColumn('next.service_id', 'v.service_id')->where(fn ($w) => $w->whereColumn('next.visited_on', '>', 'v.visited_on')->orWhere(fn ($x) => $x->whereColumn('next.visited_on', 'v.visited_on')->whereColumn('next.id', '>', 'v.id'))))
            ->select('v.*', 's.name as current_service', 'b.name as business_name', 'p.weekdays', 'p.lead_days');
        $count = 0;
        $query->chunkById(100, function ($rows) use ($today, $default, &$count) {
            foreach ($rows as $v) {
                $due = CarbonImmutable::parse($v->customer_override ?? $v->provider_due, 'Asia/Tehran')->startOfDay();
                if (! $v->customer_override && ($mask = (int) ($v->weekdays ?? 0))) {
                    for ($i = 0; $i < 7; $i++) {
                        if ($mask & (1 << $due->dayOfWeek)) {
                            break;
                        }$due = $due->addDay();
                    }
                }
                if ($due->gt($today->addDays((int) ($v->lead_days ?? $default)))) {
                    continue;
                }
                DB::transaction(function () use ($v, $due, &$count) {
                    if (! DB::table('relationships')->where(['business_id' => $v->business_id, 'customer_id' => $v->customer_id, 'state' => 'granted', 'is_muted' => false])->lockForUpdate()->exists()) {
                        return;
                    }
                    $new = DB::table('reminder_dispatches')->insertOrIgnore(['visit_id' => $v->id, 'effective_due' => $due->toDateString(), 'channel' => 'internal', 'created_at' => now(), 'updated_at' => now()]);
                    if ($new) {
                        Actor::notify((int) $v->customer_id, 'customer', 'recurring_due', 'یادآوری مراجعه', "موعد {$v->current_service} در {$v->business_name} فرا رسیده است.");
                        $count++;
                    }
                }, 3);
            }
        }, 'v.id', 'id');
        $this->info("Created {$count} internal reminders.");

        return self::SUCCESS;
    }
}
