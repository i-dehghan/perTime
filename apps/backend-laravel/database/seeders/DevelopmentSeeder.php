<?php

namespace Database\Seeders;

use App\Modules\Scheduling\BookingService;
use Illuminate\Database\Seeder;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Storage;

final class DevelopmentSeeder extends Seeder
{
    public function run(): void
    {
        if (! app()->environment('local', 'testing') || DB::getDriverName() !== 'sqlite' || ! config('pertime.local_test_auth')) {
            throw new \RuntimeException('Development fixtures require isolated local SQLite and explicit local OTP mode.');
        }
        DB::transaction(function () {
            // The namespace is reserved for invented fixture identifiers. Never update an existing account.
            $customers = ['آرمان نوری', 'ریحانه موسوی', 'سامان قاسمی', 'مهسا شریفی', 'کیان رحیمی', 'آوا اکبری', 'پیمان یزدانی', 'الهام نیک‌خواه', 'نیما فراهانی', 'پرستو سلطانی', 'سحر حیدری', 'میلاد اسدی'];
            $shops = [
                ['فرهاد باقری', 'تعمیرگاه خودرو پویش', 'تعمیرگاه خودرو', 'تهران', 'تهران', 'بازدید دوره‌ای موتور', 90, 'تنظیم فرمان', 180],
                ['وحید نصیری', 'مرکز سرویس خودرو تکین', 'تعویض روغن و سرویس خودرو', 'البرز', 'کرج', 'تعویض روغن و فیلتر', 90, 'بازدید فیلتر هوا', 90],
                ['سعید رضوانی', 'آرایشگاه مردانه باران', 'آرایشگاه', 'تهران', 'تهران', 'اصلاح مو', 30, 'اصلاح ریش', 14],
                ['سمیرا بهرامی', 'سالن زیبایی ارغوان', 'خدمات زیبایی', 'فارس', 'شیراز', 'مراقبت مو', 30, 'پاکسازی پوست صورت', 45],
                ['آیدا جعفری', 'مرکز دندانپزشکی سپیدار', 'دندانپزشکی', 'اصفهان', 'اصفهان', 'معاینه دوره‌ای', 180, 'جرم‌گیری', 180],
                ['کاوه کمالی', 'مرکز فیزیوتراپی الوند', 'فیزیوتراپی', 'همدان', 'همدان', 'جلسه فیزیوتراپی', 14, 'تمرین درمانی', 14],
                ['امین مهدوی', 'سرویس لوازم خانگی کاج', 'تعمیر لوازم خانگی', 'خراسان رضوی', 'مشهد', 'بازدید ماشین لباسشویی', 180, 'سرویس یخچال', 180],
                ['محسن پارسا', 'قالیشویی نقش و نگار', 'قالیشویی', 'آذربایجان شرقی', 'تبریز', 'شست‌وشوی فرش ماشینی', 180, 'شست‌وشوی مبلمان', 180],
                ['نازنین عابدی', 'خدمات رایانه آبان', 'خدمات رایانه', 'گیلان', 'رشت', 'سرویس و گردگیری لپ‌تاپ', 180, 'بررسی سلامت رایانه', 90],
                ['بهنام متین', 'تعمیرگاه خودرو راه نو', 'تعمیرگاه خودرو', 'فارس', 'شیراز', 'بازدید ترمز', 90, 'تعمیر و تنظیم فرمان', 180],
                ['شهاب سلیمانی', 'مرکز روغن و فیلتر تابان', 'تعویض روغن و سرویس خودرو', 'اصفهان', 'اصفهان', 'تعویض فیلتر روغن', 90, 'تنظیم باد لاستیک', 30],
                ['زهرا نادری', 'سالن زیبایی نیلوفر', 'خدمات زیبایی', 'خراسان رضوی', 'مشهد', 'کوتاهی مو', 45, 'مراقبت پوست', 30],
                ['آرزو محمودی', 'مرکز دندانپزشکی نیایش', 'دندانپزشکی', 'البرز', 'کرج', 'معاینه', 180, 'کنترل سلامت لثه', 180],
                ['آرش شمس', 'آرایشگاه ناردون', 'آرایشگاه', 'گیلان', 'رشت', 'اصلاح ساده', 30, 'اصلاح صورت', 14],
            ];
            $ids = [];
            foreach ($customers as $i => $name) {
                $ids[$i] = $this->freshAccount(sprintf('09000004%03d', $i + 1), $name, 'customer');
            }
            foreach ($shops as $i => $shop) {
                [$owner,$name,$category,$province,$city,$s1,$d1,$s2,$d2] = $shop;
                $ownerId = $this->freshAccount(sprintf('09000005%03d', $i + 1), $owner, 'provider');
                if (! $ownerId) {
                    continue;
                }
                DB::table('categories')->insertOrIgnore(['name' => $category, 'created_at' => now(), 'updated_at' => now()]);
                $cid = DB::table('categories')->where('name', $category)->value('id');
                $duration = [30, 45, 60][$i % 3];
                $bid = DB::table('businesses')->insertGetId(['owner_id' => $ownerId, 'category_id' => $cid, 'name' => $name, 'city' => $city, 'province' => $province, 'address' => 'نشانی ساختگی؛ مراجعه حضوری ندارد', 'slot_minutes' => $duration, 'created_at' => now(), 'updated_at' => now()]);
                // Only fresh synthetic businesses receive fixture photos and field definitions.
                $asset = match ($category) {
                    'آرایشگاه' => 'barber.jpg',
                    'تعمیرگاه خودرو', 'تعویض روغن و سرویس خودرو' => 'auto-maintenance.jpg',
                    default => null,
                };
                if ($asset !== null && app()->environment('local')) {
                    $source = base_path('../backend/src/Hosts/PerTime.Api/LocalPhotos/'.$asset);
                    if (is_file($source)) {
                        $path = 'business-photos/fixture-'.$bid.'-'.$asset;
                        if (Storage::disk('local')->put($path, file_get_contents($source))) {
                            DB::table('businesses')->where('id', $bid)->update(['photo_path' => $path]);
                        }
                    }
                }
                $fieldSpecs = match ($category) {
                    'تعمیرگاه خودرو', 'تعویض روغن و سرویس خودرو' => [
                        ['مدل خودرو', 'text', 'پژو ۲۰۶'], ['کارکرد (کیلومتر)', 'number', '125000'],
                        ['نوع روغن', 'text', '10W-40'],
                    ],
                    default => [],
                };
                $snapshots = [];
                foreach ($fieldSpecs as [$label, $type, $value]) {
                    $field = DB::table('field_definitions')->where('category_id', $cid)->whereNull('service_id')->where('label', $label)->first();
                    if (! $field) {
                        $id = DB::table('field_definitions')->insertGetId(['category_id' => $cid, 'label' => $label, 'type' => $type, 'required' => false, 'created_at' => now(), 'updated_at' => now()]);
                        DB::table('field_definition_versions')->insert(['field_id' => $id, 'version' => 1, 'snapshot' => json_encode(['label' => $label, 'type' => $type, 'required' => false], JSON_UNESCAPED_UNICODE), 'created_at' => now(), 'updated_at' => now()]);
                        $field = (object) ['id' => $id, 'label' => $label, 'type' => $type, 'required' => false, 'version' => 1, 'options' => null, 'active' => true];
                    }
                    if ($field->active && $field->type === $type && ! $field->required) {
                        $snapshots[] = ['id' => (string) $field->id, 'label' => $field->label, 'type' => $type, 'required' => false, 'version' => $field->version, 'options' => json_decode($field->options ?? '[]', true), 'value' => $value];
                    }
                }
                $services = [];
                foreach ([[$s1, $d1], [$s2, $d2]] as [$s,$d]) {
                    $services[] = [DB::table('services')->insertGetId(['business_id' => $bid, 'category_id' => $cid, 'name' => $s, 'recurrence_days' => $d, 'created_at' => now(), 'updated_at' => now()]), $d];
                }
                $start = $i % 2 === 0 ? '09:00' : '10:00';
                for ($day = 0; $day < 7; $day++) {
                    if ($day === 6 && $i % 4 !== 2) {
                        continue;
                    }
                    foreach ([[$start, '13:00'], ['15:00', '19:00']] as $n => [$a,$z]) {
                        DB::table('work_intervals')->insert(['business_id' => $bid, 'weekday' => $day, 'ordinal' => $n + 1, 'start_time' => $a, 'end_time' => $z]);
                    }
                }
                $today = now('Asia/Tehran')->startOfDay();
                foreach ([($i * 2) % 12, ($i * 2 + 1) % 12, ($i * 2 + 5) % 12] as $j => $k) {
                    if (! $ids[$k]) {
                        continue;
                    }
                    $mobile = sprintf('09000004%03d', $k + 1);
                    $rid = DB::table('relationships')->insertGetId(['business_id' => $bid, 'customer_id' => $ids[$k], 'mobile' => $mobile, 'state' => 'granted', 'requested_at' => now(), 'consented_at' => now(), 'created_at' => now(), 'updated_at' => now()]);
                    DB::table('consent_events')->insert(['relationship_id' => $rid, 'actor_id' => $ids[$k], 'state' => 'granted', 'created_at' => now()]);
                    foreach ($services as $n => [$sid,$days]) {
                        $visited = $today->copy()->subDays($n === 0 ? $days - $i % 7 : 2 + $i % 7);
                        $due = $visited->copy()->addDays($days)->toDateString();
                        DB::table('visits')->insert(['business_id' => $bid, 'customer_id' => $ids[$k], 'service_id' => $sid, 'visited_on' => $visited->toDateString(), 'base_due' => $due, 'provider_due' => $due, 'custom_fields' => json_encode($snapshots, JSON_UNESCAPED_UNICODE), 'created_at' => now(), 'updated_at' => now()]);
                    }
                    $date = $today->copy()->addDays($j === 2 ? -(3 * $i + 1) : 3 * $i + 1);
                    while (! DB::table('work_intervals')->where('business_id', $bid)->where('weekday', BookingService::weekday($date->toDateString()))->exists()) {
                        $date->addDay();
                    }
                    $from = BookingService::minutes($start) + $j * $duration;
                    $a = BookingService::hhmm($from);
                    $z = BookingService::hhmm($from + $duration);
                    $collision = DB::table('bookings')->where('date', $date->toDateString())->where(fn ($q) => $q->where('business_id', $bid)->orWhere('customer_id', $ids[$k]))->where('start_time', '<', $z)->where('end_time', '>', $a)->exists();
                    if (! $collision) {
                        DB::table('bookings')->insert(['business_id' => $bid, 'customer_id' => $ids[$k], 'service_id' => $services[0][0], 'date' => $date->toDateString(), 'start_time' => $a, 'end_time' => $z, 'status' => $j === 0 ? 'pending' : 'accepted', 'created_at' => now(), 'updated_at' => now()]);
                    }
                }
                $k = ($i * 2 + 8) % 12;
                if ($ids[$k]) {
                    DB::table('relationships')->insertOrIgnore(['business_id' => $bid, 'mobile' => sprintf('09000004%03d', $k + 1), 'state' => 'pending', 'requested_at' => now(), 'created_at' => now(), 'updated_at' => now()]);
                }
            }
        }, 3);
    }

    private function freshAccount(string $mobile, string $name, string $role): ?int
    {
        if (DB::table('relationships')->where('mobile', $mobile)->exists() || DB::table('accounts')->where('mobile', $mobile)->exists()) {
            return null;
        }
        $id = DB::table('accounts')->insertGetId(['mobile' => $mobile, 'display_name' => $name, 'created_at' => now(), 'updated_at' => now()]);
        DB::table('account_roles')->insert(['account_id' => $id, 'role' => $role]);

        return $id;
    }
}
