<?php

use App\Modules\Commercial\AppointmentSmsOutbox;
use App\Modules\Commercial\ReminderSmsOutbox;
use App\Modules\Notifications\AppointmentPush;
use App\Modules\Notifications\AppointmentReminders;
use Illuminate\Support\Facades\Artisan;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Hash;
use Illuminate\Support\Facades\Schedule;

Artisan::command('pertime:admin {username}', function () {
    $username = trim($this->argument('username'));
    if (! preg_match('/^[a-zA-Z0-9._-]{3,80}$/D', $username)) {
        $this->error('Invalid username.');

        return 1;
    }
    if (DB::table('accounts')->where('username', $username)->exists()) {
        $this->error('Account exists; no account was changed.');

        return 1;
    }
    $password = $this->secret('Password (minimum 12 characters)');
    if (! is_string($password) || strlen($password) < 12 || strlen($password) > 128) {
        $this->error('Password must be 12–128 characters.');

        return 1;
    }
    if ($password !== $this->secret('Confirm password')) {
        $this->error('Passwords do not match.');

        return 1;
    }
    DB::transaction(function () use ($username, $password) {
        $id = DB::table('accounts')->insertGetId(['username' => $username, 'password' => Hash::make($password), 'display_name' => 'مدیر سامانه', 'created_at' => now(), 'updated_at' => now()]);
        DB::table('account_roles')->insert(['account_id' => $id, 'role' => 'admin']);
    });
    $this->info('Administrator created.');

    return 0;
})->purpose('Create a separate administrator using a hidden password prompt');
require __DIR__.'/capacity-console.php';

Schedule::command('pertime:reminders')->everyMinute()->withoutOverlapping();

Artisan::command('pertime:sms-dispatch', function () {
    $this->info('SMS claims: '.app(ReminderSmsOutbox::class)->dispatch());
});
Artisan::command('pertime:sms-reconcile', function () {
    $this->info('SMS lookups: '.app(ReminderSmsOutbox::class)->reconcile());
});
Schedule::command('pertime:sms-dispatch')->everyMinute()->withoutOverlapping();
Schedule::command('pertime:sms-reconcile')->everyTwoMinutes()->withoutOverlapping();

Artisan::command('pertime:appointment-reminders', function () {
    $this->info('Appointment notices: '.app(AppointmentReminders::class)->generate());
});

Artisan::command('pertime:appointment-sms-dispatch', function () {
    $this->info('Appointment SMS claims: '.app(AppointmentSmsOutbox::class)->dispatch());
});

Schedule::command('pertime:appointment-reminders')->everyMinute()->withoutOverlapping();
Schedule::command('pertime:appointment-sms-dispatch')->everyMinute()->withoutOverlapping();

Artisan::command('pertime:appointment-push', function () {
    $this->info('Appointment push claims: '.app(AppointmentPush::class)->generate());
});

Schedule::command('pertime:appointment-push')->everyMinute()->withoutOverlapping();
