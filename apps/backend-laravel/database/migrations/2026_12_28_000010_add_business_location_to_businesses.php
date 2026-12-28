<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::table('businesses', function (Blueprint $table) {
            $table->decimal('latitude', 9, 6)->nullable();
            $table->decimal('longitude', 9, 6)->nullable();
        });
        if (DB::getDriverName() === 'pgsql') {
            DB::statement('ALTER TABLE businesses ADD CONSTRAINT ck_business_location_pair CHECK ((latitude IS NULL AND longitude IS NULL) OR (latitude IS NOT NULL AND longitude IS NOT NULL AND latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180))');
        } elseif (DB::getDriverName() === 'sqlite') {
            // SQLite cannot add a table CHECK without rebuilding it. Enforce
            // the same invariant on new writes without touching existing rows.
            foreach (['insert', 'update'] as $action) {
                DB::unprepared("CREATE TRIGGER ck_business_location_{$action} BEFORE {$action} ON businesses WHEN NOT ((NEW.latitude IS NULL AND NEW.longitude IS NULL) OR (NEW.latitude IS NOT NULL AND NEW.longitude IS NOT NULL AND NEW.latitude BETWEEN -90 AND 90 AND NEW.longitude BETWEEN -180 AND 180)) BEGIN SELECT RAISE(ABORT, 'Invalid business location pair'); END");
            }
        }
    }

    public function down(): void
    {
        throw new LogicException('Destructive rollback of saved business locations is not supported.');
    }
};
