<?php

return [
    'local_test_auth' => env('PERTIME_LOCAL_TEST_AUTH', false),
    'kavenegar_otp_enabled' => env('PERTIME_KAVENEGAR_OTP_ENABLED', false),
    'kavenegar_api_key' => env('PERTIME_KAVENEGAR_API_KEY'),
    'kavenegar_template' => env('PERTIME_KAVENEGAR_TEMPLATE'),
    'kavenegar_reminder_enabled' => env('PERTIME_KAVENEGAR_REMINDER_ENABLED', false),
    'kavenegar_sender' => env('PERTIME_KAVENEGAR_SENDER'),
    'sms_cutover_utc' => env('PERTIME_SMS_CUTOVER_UTC'),
    'otp_key' => env('PERTIME_OTP_KEY'),
    'otp_resend_seconds' => 60,
    'local_otp_resend_seconds' => env('PERTIME_LOCAL_OTP_RESEND_SECONDS'),
    'otp_expires_seconds' => 300,
    'session_hours' => 24,
    'timezone' => 'Asia/Tehran',
];
