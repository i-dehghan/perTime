# PerTime React portal

این برنامه، پیاده‌سازی مستقل فرانت‌اند پرتایم برای شاخه Laravel/React است. برنامه Angular قبلی بدون تغییر باقی مانده و مرجع رفتار محصول و فایل‌های PDF طراحی مشتری و کسب‌وکار است.

## راه‌اندازی

- Node.js 24+ و npm؛ بک‌اند Laravel اجرا شده در `http://127.0.0.1:8080`.
- `npm ci` و `npm run dev`، سپس `http://localhost:4200`.
- در محیط توسعه Vite درخواست‌های `/api` را به بک‌اند هدایت می‌کند. در صورت نیاز `PERTIME_API_TARGET` را تنظیم کنید. در انتشار، میزبان واحد HTTPS و reverse proxy برای `/api` لازم است.
- `npm run build` (TypeScript strict سپس Vite production build)، `npm test` (Vitest).
- `npm run test:pwa` مقابل `npm run preview` روی پورت 4173 (نسخه build شده)؛ پوسته عمومی بدون اینترنت و عدم کش API را بررسی می‌کند.
- `npm run test:e2e` فقط مقابل دیتابیس **ساختگی و قابل دورریختن** با OTP محلی فعال و حساب‌های seed اجرا شود. این تست نوبت و درخواست ایجاد می‌کند. `PERTIME_TEST_URL`، `PERTIME_TEST_CUSTOMER`، `PERTIME_TEST_PROVIDER`، `PERTIME_TEST_ADMIN` و `PERTIME_TEST_ADMIN_PASSWORD` قابل تنظیم‌اند. Chrome Playwright با `npx playwright install chromium` یا `CHROMIUM_EXECUTABLE`، در محیط محدود `CHROMIUM_RESTRICTED=1`. تصاویر در `PERTIME_TEST_ARTIFACTS` یا `/tmp/pertime-react-browser` ذخیره می‌شوند. از شماره‌ها یا دیتابیس واقعی استفاده نکنید.

## معماری

- `src/app` ترکیب مسیرها، layout و سیستم طراحی؛ HashRouter برای حفظ URLهای قبلی و lazy route modules زیر guard نقش.
- `src/features/auth` ورود چهاررقمی، ثبت نام، ورود مدیر و guard جداگانه هر نقش.
- `src/features/customer` صفحه خانه، فهرست کسب‌وکارها (ترتیب عضویت، جستجو، صفحه‌بندی مکان‌نما و بارگیری خودکار)، تاریخچه و تنظیمات.
- `src/features/provider` ایجاد کسب‌وکار، دسته‌بندی، خدمات و فیلدهای اختصاصی، برنامه‌کاری و مراجعه.
- `src/features/admin` داشبورد و مدیریت کاتالوگ و داده‌ها.
- `src/features/shared` فرم‌ها و حالت‌های loading/error/empty، رزرو، QR دعوت و پذیرش، اعلان، پشتیبانی، اشتراک و کیف پول (فقط درگاه آزمایشی وقتی بک‌اند اجازه دهد).
- `src/lib` مرز API تایپ‌شده، مدیریت داده سرور توسط TanStack Query، اعتبارسنجی/تاریخ شمسی. Cache query توسط نقش تفکیک و هنگام خروج همان نقش حذف می‌شود. هیچ token در LocalStorage ذخیره نمی‌شود.

## امنیت و حدود

`X-PerTime-Panel` برای تعیین صریح نقش و `X-PerTime-Identity: 1` برای عملیات نوشتن؛ cookieهای واقعی HttpOnly سمت Laravel صادر می‌شوند. کنترل دسترسی و اعتبارسنجی نهایی با سرور است. کد چهاررقمی در حالت محلی ایزوله و فقط با تأیید قابلیت `access-mode` و پاسخ معتبر بک‌اند، خودکار پر می‌شود و کاربر باید تأیید کند. در حالت واقعی هرگز کد از API برنمی‌گردد و کاربر پیامک را دستی وارد می‌کند. QR بدون دسترسی به دوربین از طریق متن کد هم قابل استفاده است؛ اسکن به تنهایی رضایت ثبت نمی‌کند. درخواست‌های مالی فقط به درگاه آزمایشی محدود هستند و در محصول واقعی فعال نیستند. پیامک یادآوری واقعی، درگاه پرداخت واقعی و تست روی دوربین/دستگاه فیزیکی جداگانه نیازمند تکمیل و تأیید هستند.

Manifest و service worker برای نصب و کش پوسته عمومی و فایل‌های استاتیک آماده‌اند؛ API و تصاویر خصوصی هرگز کش نمی‌شوند. در حالت آفلاین پوسته عمومی قابل مشاهده است، نه اطلاعات حساب یا عملیات رزرو. طراحی responsive با فونت آزاد Vazirmatn و RTL، تقویم شمسی و برچسب‌های فارسی ساعت مطابق PDFهای طراحی. استفاده از طرح مرجع، نه ادعای تطابق پیکسل‌به‌پیکسل با تمام فریم‌ها.

سه خروجی مستقل: `npm run build:panels` پس از ساخت نسخه ترکیبی؛
`dist/customer-panel`، `dist/provider-panel` و `dist/admin-panel`.
راهنمای اجرای مستقل در [مستند استقرار](../../docs/deployment/LARAVEL_INDEPENDENT_PANELS.md).
