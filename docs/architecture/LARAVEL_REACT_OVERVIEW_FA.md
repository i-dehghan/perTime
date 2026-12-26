# راهنمای بررسی فنی پرتایم؛ نسخه Laravel و React

این شاخه به‌صورت مستقل و با حفظ رفتار و طراحی نسخه مرجع توسعه یافته است.
هدف، قابل نگهداری بودن محصول برای تیم PHP و TypeScript، سادگی استقرار
و امکان بررسی و توسعه مستقل حوزه‌ها است؛ نه تبدیل نام فریم‌ورک در یک نمونه نمایشی.

## ساختار راهکار

| لایه | پیاده‌سازی |
|---|---|
| رابط کاربر | React 19، TypeScript strict، Vite، Router، TanStack Query، فونت Vazirmatn و RTL |
| HTTP | Laravel 13، مسیرهای نسخه‌دار `/api/v1`، validation و projection صریح DTO |
| کاربرد | ماژول‌های Identity، Catalog، Membership، Scheduling، Visits، Notifications، Admin، Commercial و Support |
| داده | SQLite برای توسعه مستقل؛ PostgreSQL برای محیط عملیاتی؛ migration و قیود در سطح دیتابیس |
| پردازش پس‌زمینه | Laravel Scheduler؛ یادآوری داخلی، ظرفیت آزاد، outbox پیامک و reconciliation |
| تضمین کیفیت | PHPUnit، Vitest، Playwright، تست هم‌زمانی PostgreSQL، CI اختصاصی و اسکن وابستگی و secrets |

```text
apps/backend-laravel/
  app/Modules/          # مالک هر قابلیت و منطق تراکنش
  app/Support/          # Actor / session access / security / pagination
  app/Console/Commands/ # پردازش‌های پس‌زمینه
  routes/              # HTTP ورودی و اتصال به Controller
  database/migrations/ # تغییرات نسخه‌دار داده
  database/seeders/    # فقط داده ساختگی محیط SQLite محلی
  tests/Feature/       # تست واقعی API و قواعد دامنه
  tests/postgresql-concurrency.py
apps/web-react/
  src/app/             # مسیرها، layout و سیستم طراحی
  src/features/        # ماژول‌های نقش‌محور و قابلیت‌های مشترک
  src/lib/             # API client تایپ‌شده، state داده سرور و locale
  public/              # manifest، worker و assetهای برند
  e2e/                 # سناریوی مرورگر روی API واقعی
```

## قواعد معماری

- **Modular Monolith:** یک فرایند Backend و یک دیتابیس، با مرزبندی
  قابلیت‌ها. جداسازی سرویس و قابلیت بر مبنای حوزه و نیاز، نه میکروسرویس
  زودهنگام و نه Repository عمومی برای همه جدول‌ها.
- **Vertical Slice:** هر ماژول Controller نازک، ورودی معتبرسازی‌شده،
  سرویس کاربردی و query محدود به نیاز همان ماژول دارد. قواعد مشترک دسترسی
  به Actor و middleware منتقل شده‌اند. مسئولیت‌های React نیز بر اساس
  Feature و Role تفکیک شده‌اند.
- **Server authority:** فرانت‌اند صرفاً UX و قضاوت اولیه دارد؛ کنترل
  دسترسی، مالکیت، رضایت، تداخل نوبت و تسویه مالی از سمت سرور و دیتابیس
  اعمال می‌شوند.
- **Privacy by default:** نشست‌های مستقل و HttpOnly؛ عدم ذخیره token در
  LocalStorage؛ اطلاعات خصوصی کسب‌وکار فقط بعد از رضایت؛ عدم ذخیره
  OTP و QR به‌صورت plaintext؛ عدم کش پاسخ خصوصی.
- **Transactional integrity:** قفل ردیف کسب‌وکار و مشتری برای جلوگیری از
  رزرو هم‌زمان؛ یکتایی درخواست و شناسه تراکنش برای جلوگیری از اعتبار
  تکراری؛ پیامک نامطمئن بدون ارسال مجدد خودکار و با حفظ مبلغ رزروشده.

## قرارداد تاریخ و ساعت

تاریخ در API به‌صورت ISO Gregorian و ساعت در منطقه Asia/Tehran ذخیره می‌شود؛
رابط کاربر تاریخ و اعداد را شمسی و فارسی نمایش می‌دهد. در برنامه کاری،
شنبه شاخص صفر است. در ماسک ترجیح مراجعه، قرارداد استاندارد DayOfWeek
(یکشنبه بیت صفر و شنبه بیت شش) حفظ شده تا با نسخه مرجع سازگار باشد.

## گردش‌های حساس

```mermaid
sequenceDiagram
    participant C as Customer
    participant R as React
    participant A as Laravel
    participant D as PostgreSQL
    C->>R: انتخاب بازه واقعی
    R->>A: POST booking
    A->>D: transaction / role / consent / locks
    D-->>A: یک رزرو یا conflict
    A-->>R: وضعیت ثبت‌شده
```

```mermaid
sequenceDiagram
    participant W as Scheduler
    participant D as Database
    participant K as Kavenegar
    W->>D: claim once + reserve verified funds
    D-->>W: durable dispatch
    W->>K: gated transport
    alt acknowledged
        W->>D: settle once
    else uncertain or crash
        W->>D: keep hold; never resend
        W->>K: later status lookup only
    end
```

درگاه واقعی پرداخت، ارسال واقعی پیامک، جابه‌جایی اطلاعات محیط قبلی،
استقرار Production و پذیرش سخت‌افزاری QR هنوز مجوز و بررسی مستقل لازم دارند.
مستند [وضعیت تطابق و تست‌ها](../migration/LARAVEL_REACT_PARITY.md) مرز بین
قابلیت پیاده‌سازی‌شده، تست‌شده و مانده را مشخص می‌کند.
