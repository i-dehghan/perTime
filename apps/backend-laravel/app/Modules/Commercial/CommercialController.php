<?php

namespace App\Modules\Commercial;

use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

final class CommercialController
{
    public function __construct(private readonly CommercialService $service) {}

    public function capabilities(Request $r)
    {
        return ['sandboxEnabled' => $this->service->sandbox($r), 'liveGatewayConfigured' => false];
    }

    public function plans(Request $r)
    {
        return $this->service->plans($r);
    }

    public function savePlan(Request $r, ?int $id = null)
    {
        $d = $r->validate(['name' => 'required|string|max:120', 'durationDays' => 'required|integer|min:1|max:3650', 'priceRial' => 'required', 'isActive' => 'required|boolean']);

        return ['id' => $this->service->savePlan($d, $id)];
    }

    public function subscriptionBusinesses()
    {
        return DB::table('businesses')->select('id', 'name')->orderBy('name')->get();
    }

    public function subscriptions(Request $r, int $id)
    {
        return $this->service->history($r, $id);
    }

    public function wallet(Request $r, int $id)
    {
        return $this->service->wallet($r, $id);
    }

    public function payments(Request $r, int $id)
    {
        return $this->service->payments($r, $id);
    }

    public function issue(Request $r, int $id)
    {
        $d = $r->validate(['requestId' => 'required|uuid', 'purpose' => 'required|in:wallet,subscription', 'amountRial' => 'required_if:purpose,wallet|nullable', 'planId' => 'required_if:purpose,subscription|nullable|integer|min:1']);

        return ['intentId' => $this->service->initiate($r, $id, $d)];
    }

    public function checkout(Request $r, int $id)
    {
        return $this->service->checkout($r, $id);
    }

    public function decide(Request $r, int $id)
    {
        $d = $r->validate(['decision' => 'required|in:paid,failed']);

        return $this->service->decide($r, $id, $d['decision']);
    }

    public function tariff()
    {
        return $this->service->tariff();
    }

    public function saveTariff(Request $r)
    {
        $d = $r->validate(['amountRial' => 'required']);

        return $this->service->saveTariff($r, $d['amountRial']);
    }

    public function report(Request $r)
    {
        return $this->service->financialReport($r);
    }
}
