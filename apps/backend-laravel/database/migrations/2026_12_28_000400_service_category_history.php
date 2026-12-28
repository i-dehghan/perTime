<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::table('services', function (Blueprint $t) {
            $t->foreignId('category_id')->nullable()->constrained('categories');
        });
        // Previous versions only stored a business category. Keep every service ID
        // and all foreign references, using that persisted category as the baseline.
        DB::table('services')->update(['category_id' => DB::table('businesses')->select('category_id')->whereColumn('businesses.id', 'services.business_id')]);
        Schema::table('services', function (Blueprint $t) {
            $t->unsignedBigInteger('category_id')->nullable(false)->change();
            $t->unique(['business_id', 'category_id', 'name'], 'services_business_category_name_unique');
            $t->index(['business_id', 'category_id', 'active'], 'services_active_activity_idx');
            $t->dropUnique(['business_id', 'name']);
        });
    }

    public function down(): void
    {
        throw new LogicException('Historical service categories cannot be rolled back without losing their ownership.');
    }
};
