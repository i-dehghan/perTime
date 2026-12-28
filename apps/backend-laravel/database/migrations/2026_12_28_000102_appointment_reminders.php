<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('appointment_reminders', function (Blueprint $t) {
            $t->foreignId('booking_id')->primary()->constrained('bookings');
            $t->boolean('enabled');
            $t->unsignedSmallInteger('amount');
            $t->string('unit', 5);
            $t->boolean('sms_enabled');
            $t->boolean('push_enabled');
            $t->timestamps();
        });
        Schema::create('appointment_reminder_dispatches', function (Blueprint $t) {
            $t->id();
            $t->foreignId('booking_id')->constrained('bookings');
            $t->date('date');
            $t->string('start_time', 5);
            $t->timestamps();
            $t->unique(['booking_id', 'date', 'start_time'], 'appointment_reminder_source');
        });
        // The existing immutable wallet delivery ledger is shared by visit and appointment claims.
        Schema::table('sms_deliveries', function (Blueprint $t) {
            $t->unsignedBigInteger('reminder_id')->nullable()->change();
            $t->foreignId('appointment_dispatch_id')->nullable()->unique()->constrained('appointment_reminder_dispatches');
        });
        Schema::create('appointment_push_subscriptions', function (Blueprint $t) {
            $t->id();
            $t->foreignId('account_id')->constrained('accounts');
            $t->string('endpoint_digest', 64)->unique();
            $t->text('destination');
            $t->timestamps();
        });
        Schema::create('appointment_push_deliveries', function (Blueprint $t) {
            $t->id();
            $t->foreignId('dispatch_id')->constrained('appointment_reminder_dispatches');
            $t->foreignId('subscription_id')->constrained('appointment_push_subscriptions');
            $t->string('state', 16);
            $t->timestamps();
            $t->unique(['dispatch_id', 'subscription_id'], 'appointment_push_once');
        });
    }

    public function down(): void
    {
        throw new LogicException('Destructive rollback of appointment notification history is not supported.');
    }
};
