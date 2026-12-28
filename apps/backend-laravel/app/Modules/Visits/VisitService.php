<?php

namespace App\Modules\Visits;

use App\Modules\Catalog\ActivityCatalog;
use App\Modules\Visits\Domain\ServiceRecurrence;
use App\Support\Actor;
use App\Support\Pagination;
use Carbon\CarbonImmutable;
use Illuminate\Database\Query\Builder;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Validation\ValidationException;

final class VisitService
{
    private function scope(Request $request): Builder
    {
        $actor = Actor::id($request);
        $role = Actor::role($request);
        $query = DB::table('visits as v')->join('services as s', 's.id', '=', 'v.service_id')
            ->join('businesses as b', 'b.id', '=', 'v.business_id')
            ->where('b.active', true)
            ->whereExists(fn ($q) => $q->selectRaw('1')->from('relationships as relationship')
                ->whereColumn('relationship.business_id', 'v.business_id')->whereColumn('relationship.customer_id', 'v.customer_id')
                ->where('relationship.state', 'granted'));
        if ($role === 'customer') {
            $query->where('v.customer_id', $actor);
        } elseif ($role === 'provider') {
            $query->where('b.owner_id', $actor);
        } else {
            abort(403);
        }

        return $query;
    }

    private function mapped(object $v, bool $provider = false): array
    {
        $fields = json_decode($v->custom_fields ?? '[]', true) ?: [];
        $result = ['id' => (string) $v->id, 'businessId' => (string) $v->business_id,
            'serviceId' => (string) $v->service_id, 'businessServiceId' => (string) $v->service_id, 'categoryId' => (string) $v->service_category_id,
            'serviceName' => $v->service_name ?? $v->service_name_live, 'visitedOn' => $v->visited_on,
            'baseDue' => $v->base_due, 'providerDue' => $v->provider_due, 'customerOverride' => $v->customer_override ?? null,
            'customFields' => $fields, 'recurrenceUnit' => $v->recurrence_unit ?? null, 'recurrenceCount' => $v->recurrence_count === null ? null : (int) $v->recurrence_count,
            'visitedAtUtc' => $v->visited_at_utc ? CarbonImmutable::parse($v->visited_at_utc, 'UTC')->toISOString() : null, 'baseDueAtUtc' => $v->base_due_at_utc ? CarbonImmutable::parse($v->base_due_at_utc, 'UTC')->toISOString() : null,
            'providerDueAtUtc' => $v->provider_due_at_utc ? CarbonImmutable::parse($v->provider_due_at_utc, 'UTC')->toISOString() : null];
        if ($provider) {
            $result += ['customerId' => (string) $v->customer_id, 'customerName' => $v->customer_name ?? '', 'note' => $v->private_note ?? ''];
        }

        return $result;
    }

    public function history(Request $request, int $businessId): array
    {
        Actor::business($request, $businessId);
        $provider = Actor::role($request) === 'provider';
        $query = $this->scope($request)->where('v.business_id', $businessId)->join('accounts as a', 'a.id', '=', 'v.customer_id')
            ->select('v.*', 's.name as service_name_live', 's.category_id as service_category_id', 'a.display_name as customer_name')
            ->orderByDesc('v.visited_on')->orderByDesc('v.id');

        return Pagination::apply($query, $request)->get()->map(fn ($v) => $this->mapped($v, $provider))->all();
    }

    private function fieldSnapshots(int $categoryId, int $serviceId, array $values): array
    {
        $definitions = DB::table('field_definitions')->where('category_id', $categoryId)->where('active', true)
            ->where(fn ($q) => $q->whereNull('service_id')->orWhere('service_id', $serviceId))->orderBy('id')->get()->keyBy('id');
        $input = [];
        foreach ($values as $v) {
            $id = (int) $v['id'];
            if (isset($input[$id]) || ! $definitions->has($id)) {
                throw ValidationException::withMessages(['customFields' => 'Invalid or duplicate field.']);
            }
            $input[$id] = trim((string) ($v['value'] ?? ''));
        }
        $out = [];
        foreach ($definitions as $d) {
            $value = $input[$d->id] ?? '';
            if ($d->type === 'number') {
                $value = strtr($value, array_combine(preg_split('//u', '۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩٫', -1, PREG_SPLIT_NO_EMPTY), str_split('01234567890123456789.')));
            }
            $options = json_decode($d->options ?? '[]', true) ?: [];
            if (($d->required && $value === '') || mb_strlen($value) > 200 ||
                ($value !== '' && $d->type === 'number' && (! preg_match('/\A[+-]?[0-9]+(?:\.[0-9]+)?\z/', $value) || ! is_finite((float) $value))) ||
                ($value !== '' && $d->type === 'select' && ! in_array($value, $options, true))) {
                throw ValidationException::withMessages(['customFields' => "Invalid value for {$d->label}."]);
            }
            $out[] = ['id' => (string) $d->id, 'label' => $d->label, 'type' => $d->type, 'required' => (bool) $d->required,
                'version' => $d->version, 'options' => $options, 'value' => $value];
        }

        return $out;
    }

    public function create(Request $request, int $businessId, array $data): string
    {
        return DB::transaction(function () use ($request, $businessId, $data) {
            $business = Actor::business($request, $businessId, true);
            $customer = (int) $data['customerId'];
            $serviceId = (int) $data['serviceId'];
            abort_unless(DB::table('relationships')->where(['business_id' => $businessId, 'customer_id' => $customer, 'state' => 'granted'])->lockForUpdate()->exists(), 404);
            $service = DB::table('services')->where(['id' => $serviceId, 'business_id' => $businessId])->first() ?? abort(404);
            if (! empty($data['requestId'])) {
                $existing = DB::table('visits')->where(['business_id' => $businessId, 'request_id' => $data['requestId']])->first();
                if ($existing) {
                    abort_unless((int) $existing->customer_id === $customer && (int) $existing->service_id === $serviceId && $existing->visited_on === $data['visitedOn'], 409);
                    if ($existing->visited_at_utc) {
                        $sameInstant = isset($data['visitTime']) ? ServiceRecurrence::localInstant($data['visitedOn'], $data['visitTime']) : null;
                        abort_unless($sameInstant && $sameInstant->getTimestamp() === strtotime($existing->visited_at_utc.' UTC'), 409);
                    } else {
                        abort_if(isset($data['visitTime']), 409);
                    }

                    return (string) $existing->id;
                }
            }
            abort_unless(ActivityCatalog::canOffer($business, $service), 404);
            $unit = $service->recurrence_unit ?? 'day';
            $count = (int) $service->recurrence_days;
            $occurrence = ServiceRecurrence::calculate($data['visitedOn'], $data['visitTime'] ?? null, $count, $unit, $data['providerDue'] ?? null, CarbonImmutable::now('Asia/Tehran'));
            abort_unless($occurrence !== null, 422, 'Invalid visit date, time or recurrence.');
            $fields = $this->fieldSnapshots((int) $service->category_id, $serviceId, $data['customFields'] ?? []);

            return (string) DB::table('visits')->insertGetId([
                'business_id' => $businessId, 'customer_id' => $customer, 'service_id' => $serviceId, 'service_name' => $service->name,
                'visited_on' => $data['visitedOn'], 'recurrence_unit' => $unit, 'recurrence_count' => $count,
                'private_note' => $data['note'] ?? null, 'custom_fields' => json_encode($fields, JSON_UNESCAPED_UNICODE),
                'request_id' => $data['requestId'] ?? null, 'created_at' => now(), 'updated_at' => now(),
            ] + $occurrence);
        }, 3);
    }

    public function preferences(Request $request, int $businessId): array
    {
        Actor::business($request, $businessId);
        $p = DB::table('reminder_preferences')->where(['business_id' => $businessId, 'customer_id' => Actor::id($request)])->first();
        $r = DB::table('relationships')->where(['business_id' => $businessId, 'customer_id' => Actor::id($request), 'state' => 'granted'])->first() ?? abort(404);

        return ['weekdays' => (int) ($p->weekdays ?? 0), 'leadDays' => (int) ($p->lead_days ?? (DB::table('platform_settings')->where('key', 'reminder_default')->value('value') ?? 3)),
            'enabled' => (bool) ($p->enabled ?? true) && ! (bool) $r->is_muted, 'smsEnabled' => (bool) ($p->sms_enabled ?? false)];
    }

    public function savePreferences(Request $request, int $businessId, array $data): void
    {
        DB::transaction(function () use ($request, $businessId, $data) {
            Actor::business($request, $businessId, true);
            $customer = Actor::id($request);
            // SMS opt-in stored only; no external send without approved provider configuration.
            $values = ['weekdays' => $data['weekdays'], 'enabled' => $data['enabled'], 'lead_days' => $data['leadDays'], 'sms_enabled' => $data['smsEnabled'] ?? false, 'updated_at' => now()];
            DB::table('reminder_preferences')->updateOrInsert(['business_id' => $businessId, 'customer_id' => $customer], $values + ['created_at' => now()]);
            DB::table('relationships')->where(['business_id' => $businessId, 'customer_id' => $customer, 'state' => 'granted'])->update(['is_muted' => ! $data['enabled'], 'updated_at' => now()]);
        }, 3);
    }

    public function recurring(Request $request, ?int $businessId = null): array
    {
        if ($businessId !== null) {
            Actor::business($request, $businessId);
        }
        // Select latest visit per customer/business/service, using date, timestamp, then ID.
        $query = $this->scope($request)
            ->whereNotExists(fn ($q) => $q->selectRaw('1')->from('visits as n')
                ->whereColumn('n.business_id', 'v.business_id')->whereColumn('n.customer_id', 'v.customer_id')
                ->whereColumn('n.service_id', 'v.service_id')
                ->where(fn ($w) => $w->whereColumn('n.visited_on', '>', 'v.visited_on')->orWhere(fn ($x) => $x->whereColumn('n.visited_on', 'v.visited_on')->whereRaw('(COALESCE(n.visited_at_utc, n.created_at) > COALESCE(v.visited_at_utc, v.created_at) OR (COALESCE(n.visited_at_utc, n.created_at) = COALESCE(v.visited_at_utc, v.created_at) AND n.id > v.id))'))))
            ->join('relationships as r', function ($join) {
                $join->on('r.business_id', '=', 'v.business_id')->on('r.customer_id', '=', 'v.customer_id')->where('r.state', 'granted');
            })
            ->leftJoin('reminder_preferences as p', function ($join) {
                $join->on('p.business_id', '=', 'v.business_id')->on('p.customer_id', '=', 'v.customer_id');
            })
            ->where('s.active', true)->whereColumn('s.category_id', 'b.category_id')
            ->whereExists(fn ($q) => $q->selectRaw('1')->from('categories as c')->whereColumn('c.id', 's.category_id')->where('c.active', true))
            ->select('v.*', 's.name as service_name_live', 's.category_id as service_category_id', 'r.is_muted', 'p.weekdays', 'p.lead_days', 'p.enabled as preference_enabled')
            ->orderBy('v.provider_due')->orderBy('v.id');
        if ($businessId !== null) {
            $query->where('v.business_id', $businessId);
        }

        $defaultLead = (int) (DB::table('platform_settings')->where('key', 'reminder_default')->value('value') ?? 3);

        return Pagination::apply($query, $request)->get()->map(function ($v) use ($defaultLead) {
            $days = (int) ($v->weekdays ?? 0);
            $suggested = ServiceRecurrence::effectiveDate((object) array_replace((array) $v, ['customer_override' => null]));
            $effective = ServiceRecurrence::effectiveDate($v);

            return $this->mapped($v) + ['visitId' => (string) $v->id, 'suggestedDue' => $suggested->format('Y-m-d'),
                'effectiveDue' => $effective->format('Y-m-d'), 'effectiveDueAtUtc' => $v->provider_due_at_utc ? $effective->setTimezone(new \DateTimeZone('UTC'))->format(DATE_ATOM) : null, 'remindersEnabled' => ! (bool) $v->is_muted && (bool) ($v->preference_enabled ?? true),
                'weekdays' => $days, 'leadDays' => (int) ($v->lead_days ?? $defaultLead)];
        })->all();
    }

    public function override(Request $request, int $businessId, int $visitId, ?string $date): void
    {
        DB::transaction(function () use ($request, $businessId, $visitId, $date) {
            Actor::business($request, $businessId, true);
            $visit = $this->scope($request)->where('v.id', $visitId)->where('v.business_id', $businessId)->select('v.*')->first() ?? abort(404);
            abort_if($date !== null && ($date <= $visit->visited_on || $date < CarbonImmutable::now('Asia/Tehran')->toDateString()), 422);
            DB::table('visits')->where('id', $visitId)->update(['customer_override' => $date, 'updated_at' => now()]);
        }, 3);
    }
}
