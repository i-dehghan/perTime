<?php

namespace App\Modules\Catalog;

use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Storage;
use Throwable;

/** Owner-scoped, bounded normalized JPEG media. File names never come from the client. */
final class BusinessPhotoService
{
    public const MaxInputBytes = 4 * 1024 * 1024;

    private const MaxOutputBytes = 1024 * 1024;

    public function replace(int $ownerId, int $businessId, string $bytes, string $mediaType): void
    {
        $safe = $this->normalize($bytes, $mediaType);
        $path = 'business-photos/'.bin2hex(random_bytes(16)).'.jpg';
        abort_unless(Storage::disk('local')->put($path, $safe), 503);
        try {
            $old = DB::transaction(function () use ($ownerId, $businessId, $path) {
                $business = $this->owned($ownerId, $businessId);
                DB::table('businesses')->where('id', $businessId)->update(['photo_path' => $path, 'updated_at' => now()]);

                return $business->photo_path;
            }, 3);
        } catch (Throwable $error) {
            // Avoid leaving a new unreferenced file on a failed write; in an
            // indeterminate commit state never delete the file currently in use.
            try {
                if (! DB::table('businesses')->where('photo_path', $path)->exists()) {
                    Storage::disk('local')->delete($path);
                }
            } catch (Throwable) {
                // Preserve the original failure; an unreferenced file remains private.
            }
            throw $error;
        }
        $this->deleteUnreferenced($old);
    }

    public function remove(int $ownerId, int $businessId): void
    {
        $old = DB::transaction(function () use ($ownerId, $businessId) {
            $business = $this->owned($ownerId, $businessId);
            if ($business->photo_path !== null) {
                DB::table('businesses')->where('id', $businessId)->update(['photo_path' => null, 'updated_at' => now()]);
            }

            return $business->photo_path;
        }, 3);
        $this->deleteUnreferenced($old);
    }

    private function owned(int $ownerId, int $businessId): object
    {
        return DB::table('businesses')->where('id', $businessId)->where('owner_id', $ownerId)->where('active', true)->lockForUpdate()->first() ?? abort(404);
    }

    private function deleteUnreferenced(?string $path): void
    {
        if ($path && ! DB::table('businesses')->where('photo_path', $path)->exists()) {
            Storage::disk('local')->delete($path);
        }
    }

    private function normalize(string $bytes, string $mediaType): string
    {
        $allowed = ['image/jpeg' => IMAGETYPE_JPEG, 'image/png' => IMAGETYPE_PNG, 'image/webp' => IMAGETYPE_WEBP];
        abort_unless(isset($allowed[$mediaType]), 415);
        abort_if(strlen($bytes) > self::MaxInputBytes, 413);
        $meta = @getimagesizefromstring($bytes);
        abort_unless($meta && $meta[2] === $allowed[$mediaType] && $meta[0] > 0 && $meta[1] > 0 && $meta[0] <= 4096 && $meta[1] <= 4096 && $meta[0] * $meta[1] <= 12_000_000, 422);
        $image = @imagecreatefromstring($bytes);
        abort_unless($image, 422);
        $factor = min(1, 1024 / max($meta[0], $meta[1]));
        $width = max(1, (int) round($meta[0] * $factor));
        $height = max(1, (int) round($meta[1] * $factor));
        $canvas = imagecreatetruecolor($width, $height);
        abort_unless($canvas, 422);
        imagefill($canvas, 0, 0, imagecolorallocate($canvas, 255, 255, 255));
        abort_unless(imagecopyresampled($canvas, $image, 0, 0, 0, 0, $width, $height, $meta[0], $meta[1]), 422);
        // Re-encode rather than retaining untrusted metadata or original content.
        ob_start();
        $encoded = imagejpeg($canvas, null, 85);
        $safe = ob_get_clean();
        abort_unless($encoded && is_string($safe) && strlen($safe) <= self::MaxOutputBytes, 422);

        return $safe;
    }
}
