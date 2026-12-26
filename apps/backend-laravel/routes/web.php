<?php

use Illuminate\Support\Facades\Route;

Route::get('/', fn () => response()->json(['name' => 'PerTime', 'api' => '/api/v1/status']));
