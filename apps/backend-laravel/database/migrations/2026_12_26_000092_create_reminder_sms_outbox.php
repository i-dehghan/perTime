<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('sms_deliveries', function (Blueprint $t) {
            $t->id();
            $t->foreignId('reminder_id')->constrained('reminder_dispatches')->unique();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('tariff_id')->constrained('sms_tariff_revisions');
            $t->unsignedBigInteger('local_id')->unique();
            $t->unsignedBigInteger('charge_rial');
            $t->string('state', 16);
            $t->unsignedBigInteger('provider_message_id')->nullable()->unique();
            $t->timestamp('settled_at')->nullable();
            $t->timestamp('last_status_at')->nullable();
            $t->unsignedSmallInteger('last_status_code')->nullable();
            $t->timestamps();
            $t->index(['business_id', 'state']);
            $t->index(['state', 'created_at', 'last_status_at']);
        });
    }

    public function down(): void
    {
        throw new LogicException('Destructive rollback of SMS financial history is not supported.');
    }
};
