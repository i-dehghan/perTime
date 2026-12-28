<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::table('relationships', function (Blueprint $t) {
            // Every previous relationship originated in an owner invitation or QR.
            // Preserve its identity, state, customer linkage and consent history.
            $t->string('direction', 12)->default('provider');
        });
    }

    public function down(): void
    {
        throw new LogicException('Relationship request direction cannot be removed without losing consent history.');
    }
};
