<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::table('services', function (Blueprint $t) {
            $t->unsignedSmallInteger('duration_minutes')->nullable();
            $t->string('recurrence_unit', 5)->default('day');
        });
        Schema::table('visits', function (Blueprint $t) {
            $t->string('recurrence_unit', 5)->nullable();
            $t->unsignedSmallInteger('recurrence_count')->nullable();
            $t->timestamp('visited_at_utc')->nullable();
            $t->timestamp('base_due_at_utc')->nullable();
            $t->timestamp('provider_due_at_utc')->nullable();
        });
        Schema::table('bookings', function (Blueprint $t) {
            $t->index(['customer_id', 'date', 'start_time', 'id'], 'booking_recent_customer');
        });
    }

    public function down(): void
    {
        throw new RuntimeException('This migration is additive. Downgrade requires an approved data migration.');
    }
};
