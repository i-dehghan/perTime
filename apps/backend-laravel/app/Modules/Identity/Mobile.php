<?php

namespace App\Modules\Identity;

use Illuminate\Validation\ValidationException;

final class Mobile
{
    public static function normalize(string $input): string
    {
        if (mb_strlen($input) > 64) {
            throw ValidationException::withMessages(['mobile' => ['شماره همراه معتبر ایرانی را وارد کنید.']]);
        }
        $input = trim($input);
        $number = str_replace(['۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹', '٠', '١', '٢', '٣', '٤', '٥', '٦', '٧', '٨', '٩'], array_merge(range(0, 9), range(0, 9)), $input);
        $number = str_replace([' ', '-'], '', $number);
        if (str_starts_with($number, '+98')) {
            $number = '0'.substr($number, 3);
        } elseif (str_starts_with($number, '0098')) {
            $number = '0'.substr($number, 4);
        }
        if (! preg_match('/^09(?![46])[0-9]{9}$/D', $number)) {
            throw ValidationException::withMessages(['mobile' => ['شماره همراه معتبر ایرانی را وارد کنید.']]);
        }

        return $number;
    }
}
