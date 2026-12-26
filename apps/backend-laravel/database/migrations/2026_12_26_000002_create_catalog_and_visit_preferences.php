<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::table('categories', function (Blueprint $table) {
            $table->unsignedSmallInteger('default_interval_days')->nullable();
        });
        Schema::create('field_definitions', function (Blueprint $table) {
            $table->id();
            $table->foreignId('category_id')->constrained('categories');
            $table->foreignId('service_id')->nullable()->constrained('services');
            $table->string('label', 100);
            $table->string('type', 10);
            $table->boolean('required')->default(false);
            $table->json('options')->nullable();
            $table->unsignedInteger('version')->default(1);
            $table->boolean('active')->default(true);
            $table->timestamps();
            $table->index(['category_id', 'service_id', 'active']);
        });
        Schema::create('field_definition_versions', function (Blueprint $table) {
            $table->id();
            $table->foreignId('field_id')->constrained('field_definitions');
            $table->unsignedInteger('version');
            $table->json('snapshot');
            $table->timestamps();
            $table->unique(['field_id', 'version']);
        });
        Schema::table('visits', function (Blueprint $table) {
            $table->string('service_name', 150)->nullable();
            $table->text('private_note')->nullable();
            $table->date('customer_override')->nullable();
            $table->string('request_id', 100)->nullable();
            $table->unique(['business_id', 'request_id']);
        });
        Schema::create('reminder_preferences', function (Blueprint $table) {
            $table->id();
            $table->foreignId('business_id')->constrained('businesses');
            $table->foreignId('customer_id')->constrained('accounts');
            $table->unsignedTinyInteger('weekdays')->default(0);
            $table->unsignedTinyInteger('lead_days')->default(3);
            $table->boolean('enabled')->default(true);
            $table->boolean('sms_enabled')->default(false);
            $table->timestamps();
            $table->unique(['business_id', 'customer_id']);
        });
        Schema::create('platform_settings', function (Blueprint $table) {
            $table->string('key', 100)->primary();
            $table->string('value', 200);
            $table->timestamps();
        });
        Schema::create('reminder_dispatches', function (Blueprint $table) {
            $table->id();
            $table->foreignId('visit_id')->constrained('visits');
            $table->date('effective_due');
            $table->string('channel', 20);
            $table->timestamps();
            $table->unique(['visit_id', 'effective_due', 'channel']);
        });
    }

    public function down(): void
    {
        // No destructive rollback of persisted visits or consent preferences.
        throw new LogicException('Restore an authorized backup instead of destructive rollback.');
    }
};
