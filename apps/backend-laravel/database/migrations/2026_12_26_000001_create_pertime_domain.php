<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('accounts', function (Blueprint $t) {
            $t->id();
            $t->string('mobile', 11)->nullable()->unique();
            $t->string('username')->nullable()->unique();
            $t->string('password')->nullable();
            $t->string('display_name', 100);
            $t->boolean('active')->default(true);
            $t->timestamps();
        });
        Schema::create('account_roles', function (Blueprint $t) {
            $t->foreignId('account_id')->constrained('accounts');
            $t->string('role', 12);
            $t->primary(['account_id', 'role']);
        });
        Schema::create('panel_sessions', function (Blueprint $t) {
            $t->id();
            $t->foreignId('account_id')->constrained('accounts');
            $t->string('role', 12);
            $t->string('digest', 64)->unique();
            $t->timestamp('expires_at');
            $t->timestamp('revoked_at')->nullable();
            $t->timestamps();
            $t->index(['account_id', 'role']);
        });
        Schema::create('otp_challenges', function (Blueprint $t) {
            $t->uuid('id')->primary();
            $t->string('mobile', 11);
            $t->string('role', 12);
            $t->string('digest', 64);
            $t->unsignedTinyInteger('attempts')->default(0);
            $t->timestamp('expires_at');
            $t->timestamp('consumed_at')->nullable();
            $t->timestamps();
            $t->unique(['mobile', 'role']);
        });
        Schema::create('categories', function (Blueprint $t) {
            $t->id();
            $t->foreignId('parent_id')->nullable()->constrained('categories');
            $t->string('name', 120)->unique();
            $t->boolean('active')->default(true);
            $t->timestamps();
        });
        Schema::create('businesses', function (Blueprint $t) {
            $t->id();
            $t->foreignId('owner_id')->constrained('accounts');
            $t->foreignId('category_id')->constrained('categories');
            $t->string('name', 150);
            $t->string('province', 80);
            $t->string('city', 80);
            $t->string('address', 500)->default('');
            $t->string('photo_path')->nullable();
            $t->boolean('active')->default(true);
            $t->boolean('listed')->default(true);
            $t->unsignedSmallInteger('booking_capacity')->default(1);
            $t->unsignedSmallInteger('slot_minutes')->default(60);
            $t->timestamps();
            $t->index(['owner_id', 'active']);
            $t->index(['listed', 'active', 'id']);
        });
        Schema::create('services', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->string('name', 150);
            $t->boolean('active')->default(true);
            $t->unsignedSmallInteger('recurrence_days')->default(30);
            $t->timestamps();
            $t->unique(['business_id', 'name']);
        });
        Schema::create('relationships', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('customer_id')->nullable()->constrained('accounts');
            $t->string('mobile', 11);
            $t->string('state', 20)->default('pending');
            $t->boolean('is_saved')->default(false);
            $t->boolean('is_muted')->default(false);
            $t->timestamp('requested_at');
            $t->timestamp('consented_at')->nullable();
            $t->timestamps();
            $t->unique(['business_id', 'mobile']);
            $t->index(['customer_id', 'state', 'business_id']);
        });
        Schema::create('consent_events', function (Blueprint $t) {
            $t->id();
            $t->foreignId('relationship_id')->constrained('relationships');
            $t->foreignId('actor_id')->constrained('accounts');
            $t->string('state', 20);
            $t->timestamp('created_at');
        });
        Schema::create('qr_codes', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('customer_id')->nullable()->constrained('accounts');
            $t->string('purpose', 20);
            $t->string('digest', 64)->unique();
            $t->timestamp('expires_at');
            $t->timestamp('consumed_at')->nullable();
            $t->timestamps();
            $t->index(['business_id', 'purpose', 'customer_id']);
        });
        Schema::create('work_intervals', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->unsignedTinyInteger('weekday');
            $t->unsignedTinyInteger('ordinal');
            $t->string('start_time', 5);
            $t->string('end_time', 5);
            $t->unique(['business_id', 'weekday', 'ordinal']);
        });
        Schema::create('holidays', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->date('date');
            $t->string('reason', 120)->nullable();
            $t->unique(['business_id', 'date']);
        });
        Schema::create('bookings', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('customer_id')->constrained('accounts');
            $t->foreignId('service_id')->constrained('services');
            $t->date('date');
            $t->string('start_time', 5);
            $t->string('end_time', 5);
            $t->string('status', 20)->default('pending');
            $t->timestamps();
            $t->index(['business_id', 'date', 'status', 'start_time']);
            $t->index(['customer_id', 'date', 'status']);
        });
        Schema::create('visits', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('customer_id')->constrained('accounts');
            $t->foreignId('service_id')->constrained('services');
            $t->date('visited_on');
            $t->date('base_due');
            $t->date('provider_due');
            $t->json('custom_fields')->nullable();
            $t->timestamps();
            $t->index(['customer_id', 'business_id', 'visited_on']);
        });
        Schema::create('notifications', function (Blueprint $t) {
            $t->id();
            $t->foreignId('account_id')->constrained('accounts');
            $t->string('role', 12);
            $t->string('title', 200);
            $t->text('body');
            $t->string('kind', 32);
            $t->timestamp('read_at')->nullable();
            $t->timestamps();
            $t->index(['account_id', 'role', 'read_at', 'id']);
        });
    }

    public function down(): void
    {
        foreach (array_reverse(['accounts', 'account_roles', 'panel_sessions', 'otp_challenges', 'categories', 'businesses', 'services', 'relationships', 'consent_events', 'qr_codes', 'work_intervals', 'holidays', 'bookings', 'visits', 'notifications']) as $table) {
            Schema::dropIfExists($table);
        }
    }
};
