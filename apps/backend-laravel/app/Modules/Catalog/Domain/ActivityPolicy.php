<?php

namespace App\Modules\Catalog\Domain;

/** A business has just one current activity; a service keeps its original category. */
final class ActivityPolicy
{
    public static function offered(int $currentCategory, int $serviceCategory, bool $serviceActive, bool $categoryActive): bool
    {
        return $serviceActive && $categoryActive && $currentCategory === $serviceCategory;
    }

    public static function conflicts(int $targetCategory, int $serviceCategory, bool $active): bool
    {
        return $active && $targetCategory !== $serviceCategory;
    }
}
