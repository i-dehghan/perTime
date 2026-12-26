<?php

namespace Tests\Unit;

use App\Support\LocalOtpConfiguration;
use PHPUnit\Framework\TestCase;

final class LocalOtpConfigurationTest extends TestCase
{
    public function test_private_file_only_applies_in_local_environment(): void
    {
        $path = tempnam(sys_get_temp_dir(), 'otp-config-test-');
        try {
            $config = ['enabled' => true, 'apiKey' => 'ExampleTestingIdentifier', 'mode' => 'send', 'template' => '', 'sender' => '', 'signingKey' => str_repeat('x', 64)];
            file_put_contents($path, json_encode(['otp' => $config], JSON_THROW_ON_ERROR));
            $this->assertSame([], LocalOtpConfiguration::read($path, 'production'));
            $this->assertSame([], LocalOtpConfiguration::read($path, 'testing'));
            $actual = LocalOtpConfiguration::read($path, 'local');
            $this->assertTrue($actual['kavenegar_otp_enabled']);
            $this->assertSame('send', $actual['kavenegar_otp_mode']);
            $this->assertSame('', $actual['kavenegar_otp_sender']);
            $this->assertSame($config['signingKey'], $actual['otp_key']);
        } finally {
            unlink($path);
        }
    }

    public function test_malformed_private_file_fails_closed(): void
    {
        $path = tempnam(sys_get_temp_dir(), 'otp-config-test-');
        try {
            file_put_contents($path, '{"otp":{"enabled":true,"apiKey":"invalid-key"}}');
            $this->expectExceptionMessage('Local OTP configuration is invalid.');
            LocalOtpConfiguration::read($path, 'local');
        } finally {
            unlink($path);
        }
    }
}
