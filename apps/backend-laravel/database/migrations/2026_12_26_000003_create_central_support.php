<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('support_tickets', function (Blueprint $t) {
            $t->id();
            $t->foreignId('requester_id')->constrained('accounts');
            $t->string('requester_role', 12);
            $t->foreignId('business_id')->nullable()->constrained('businesses');
            $t->uuid('request_id');
            $t->string('subject', 160);
            $t->string('status', 20)->default('open');
            $t->timestamps();
            $t->unique(['requester_id', 'requester_role', 'request_id']);
            $t->index(['requester_id', 'requester_role', 'updated_at']);
        });
        Schema::create('support_messages', function (Blueprint $t) {
            $t->id();
            $t->foreignId('ticket_id')->constrained('support_tickets');
            $t->foreignId('actor_id')->constrained('accounts');
            $t->string('actor_role', 12);
            $t->uuid('request_id');
            $t->text('body');
            $t->timestamps();
            $t->unique(['ticket_id', 'request_id']);
        });
    }

    public function down(): void
    {
        throw new LogicException('Destructive rollback is not supported.');
    }
};
