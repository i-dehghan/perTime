<?php

namespace App\Modules\Identity;

use Illuminate\Database\Eloquent\Model;

final class PanelSession extends Model
{
    protected $table = 'panel_sessions';

    protected $fillable = ['account_id', 'role', 'digest', 'expires_at'];

    protected $hidden = ['digest'];

    protected function casts(): array
    {
        return ['expires_at' => 'immutable_datetime', 'revoked_at' => 'immutable_datetime'];
    }
}
