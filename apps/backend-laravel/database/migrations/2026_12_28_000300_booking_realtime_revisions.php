<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('booking_realtime_revisions', function (Blueprint $table) {
            $table->foreignId('account_id')->constrained('accounts')->cascadeOnDelete();
            $table->string('role', 16);
            $table->unsignedBigInteger('revision')->default(0);
            $table->primary(['account_id', 'role']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('booking_realtime_revisions');
    }
};
