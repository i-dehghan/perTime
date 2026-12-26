<?php

namespace App\Support;

use Illuminate\Database\Query\Builder;
use Illuminate\Http\Request;

final class Pagination
{
    public static function apply(Builder $query, Request $request, int $default = 50): Builder
    {
        $input = $request->validate(['page' => 'sometimes|integer|min:1|max:10000', 'size' => 'sometimes|integer|min:1|max:100']);
        $size = (int) ($input['size'] ?? $default);

        return $query->forPage((int) ($input['page'] ?? 1), $size);
    }
}
