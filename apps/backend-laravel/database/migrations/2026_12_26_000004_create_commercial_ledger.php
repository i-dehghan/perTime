<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('subscription_plans', function (Blueprint $t) {
            $t->id();
            $t->string('name', 120)->unique();
            $t->unsignedSmallInteger('duration_days');
            $t->unsignedBigInteger('price_rial');
            $t->boolean('is_active')->default(true);
            $t->timestamps();
        });
        Schema::create('payment_intents', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('actor_id')->constrained('accounts');
            $t->uuid('request_id');
            $t->string('purpose', 20);
            $t->string('gateway', 40);
            $t->unsignedBigInteger('amount_rial');
            $t->foreignId('plan_id')->nullable()->constrained('subscription_plans');
            $t->string('plan_name')->nullable();
            $t->unsignedSmallInteger('plan_duration_days')->nullable();
            $t->string('state', 20)->default('bound');
            $t->string('gateway_state', 20)->default('pending');
            $t->string('reference', 100)->nullable()->unique();
            $t->timestamp('settled_at')->nullable();
            $t->timestamps();
            $t->unique(['business_id', 'request_id']);
        });
        Schema::create('wallet_entries', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('payment_id')->constrained('payment_intents')->unique();
            $t->string('kind', 16);
            $t->unsignedBigInteger('amount_rial');
            $t->unsignedBigInteger('balance_after_rial');
            $t->timestamps();
            $t->index(['business_id', 'id']);
        });
        Schema::create('business_subscriptions', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('payment_id')->constrained('payment_intents')->unique();
            $t->foreignId('plan_id')->constrained('subscription_plans');
            $t->string('plan_name');
            $t->unsignedSmallInteger('duration_days');
            $t->unsignedBigInteger('price_rial');
            $t->timestamp('starts_at');
            $t->timestamp('ends_at');
            $t->timestamps();
            $t->index(['business_id', 'ends_at']);
        });
        Schema::create('sms_tariff_revisions', function (Blueprint $t) {
            $t->id();
            $t->unsignedBigInteger('amount_rial');
            $t->foreignId('actor_id')->constrained('accounts');
            $t->timestamps();
        });
    }

    public function down(): void
    {
        throw new LogicException('Destructive rollback of financial history is not supported.');
    }
};
