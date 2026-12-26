<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('capacity_watches', function (Blueprint $t) {
            $t->id();
            $t->foreignId('business_id')->constrained('businesses');
            $t->foreignId('customer_id')->constrained('accounts');
            $t->foreignId('service_id')->constrained('services');
            $t->foreignId('relationship_id')->constrained('relationships');
            $t->date('date');
            $t->string('start_time', 5);
            $t->string('end_time', 5);
            $t->boolean('active')->default(true);
            $t->timestamp('fulfilled_at')->nullable();
            $t->timestamps();
            $t->index(['active', 'id']);
            $t->index(['customer_id', 'business_id', 'active']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('capacity_watches');
    }
};
