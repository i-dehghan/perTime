<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('business_creation_requests', function (Blueprint $t) {
            $t->foreignId('owner_id')->constrained('accounts');
            $t->uuid('request_id');
            $t->foreignId('business_id')->constrained('businesses');
            $t->string('payload_digest', 64);
            $t->timestamp('created_at');
            $t->primary(['owner_id', 'request_id']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('business_creation_requests');
    }
};
