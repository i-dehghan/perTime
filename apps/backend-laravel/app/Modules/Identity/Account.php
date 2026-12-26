<?php

namespace App\Modules\Identity;

use Illuminate\Database\Eloquent\Model;

final class Account extends Model
{
    protected $table = 'accounts';

    protected $hidden = ['password', 'mobile'];

    protected function casts(): array
    {
        return ['active' => 'boolean'];
    }
}
