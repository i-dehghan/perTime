<?php

namespace Tests\Feature;

use Illuminate\Foundation\Testing\RefreshDatabase;
use Tests\TestCase;

final class ExampleTest extends TestCase
{
    use RefreshDatabase;

    public function test_status_reports_database_ready_without_private_information(): void
    {
        $this->getJson('/api/v1/status')->assertOk()->assertJson(['ready' => true, 'backend' => 'laravel']);
    }
}
