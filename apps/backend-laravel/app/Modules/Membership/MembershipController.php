<?php

namespace App\Modules\Membership;

use App\Modules\Identity\Mobile;
use App\Support\Actor;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;

final class MembershipController
{
    public function __construct(private MembershipService $service) {}

    public function providerRequests(Request $r, int $businessId)
    {
        Actor::business($r, $businessId);

        return DB::table('relationships')->where('business_id', $businessId)->orderByDesc('requested_at')->orderByDesc('id')->get()->map(fn ($x) => ['id' => (string) $x->id, 'state' => $x->state, 'direction' => $x->direction, 'mobileHint' => '••••'.substr($x->mobile, -4), 'requestedUtc' => Carbon::parse($x->requested_at)->toISOString()]);
    }

    public function customerRequests(Request $r)
    {
        return DB::table('relationships as rel')->join('businesses as b', 'b.id', '=', 'rel.business_id')->where('rel.mobile', $r->attributes->get('identity')->mobile)
            ->where(fn ($q) => $q->whereNull('rel.customer_id')->orWhere('rel.customer_id', Actor::id($r)))->where('b.active', true)
            ->orderByDesc('rel.requested_at')->orderByDesc('rel.id')->get(['rel.*', 'b.name'])->map(fn ($x) => ['relationshipId' => (string) $x->id, 'businessId' => (string) $x->business_id, 'businessName' => $x->name, 'state' => $x->state, 'direction' => $x->direction, 'requestedUtc' => Carbon::parse($x->requested_at)->toISOString(), 'consentedUtc' => $x->consented_at ? Carbon::parse($x->consented_at)->toISOString() : null]);
    }

    public function request(Request $r, int $businessId)
    {
        return $this->service->request($r, $businessId, Mobile::normalize($r->validate(['mobile' => 'required|string|max:32'])['mobile']));
    }

    public function customerRequest(Request $r)
    {
        return $this->service->customerRequest($r, (int) $r->validate(['businessId' => 'required|integer|min:1'])['businessId']);
    }

    public function providerDecide(Request $r, int $businessId, int $id)
    {
        return $this->service->providerDecide($r, $businessId, $id, $r->validate(['state' => 'required|in:granted,rejected'])['state']);
    }

    public function decide(Request $r, int $id)
    {
        return $this->service->decide($r, $id, $r->validate(['state' => 'required|in:granted,rejected,revoked'])['state']);
    }

    public function invite(Request $r, int $businessId)
    {
        return $this->service->issue($r, $businessId, 'invite');
    }

    public function redeemInvite(Request $r)
    {
        return $this->service->redeemInvite($r, $r->validate(['code' => 'required|string|max:100'])['code']);
    }

    public function checkIn(Request $r, int $businessId)
    {
        return $this->service->issue($r, $businessId, 'check-in');
    }

    public function redeemCheckIn(Request $r, int $businessId)
    {
        return $this->service->redeemCheckIn($r, $businessId, $r->validate(['code' => 'required|string|max:100'])['code']);
    }
}
