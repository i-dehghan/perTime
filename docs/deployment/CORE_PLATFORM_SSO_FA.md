# ورود یکپارچه PerTime و CorePlatform برای ارائه

این شاخه مستقل از شاخه اصلی توسعه و شاخه Laravel/React است. CorePlatform سرویس احراز هویت مستقلی اختراع نمی‌کند؛ صادرکننده هویت آن Imbria است. هر محصول OAuth Client و نشست متعلق به خود را دارد. ورود به CorePlatform و سپس PerTime در همان Tenant از نشست مرکزی استفاده می‌کند و تنها در صورت نیاز، رضایت محصول بعدی را می‌گیرد.

## اجرای محلی

سه مخزن را در سه پوشه جدا کنار هم قرار دهید. نسخه‌های وابسته به ارائه دقیقاً این Commitها هستند:

- PerTime: `feature/core-platform-sso` (.NET 10 / Angular)
- IAM: `fdcd0224b56b64bd13d8b6f57ad7e69699343b9e` (0.26)
- CorePlatform: `de4abaa6e1c157de78bf49aee2aa768153fe696f`

پیش‌نیاز: Node.js 24، .NET SDK 10.0.100، گیت و HTTPS localhost قابل اعتماد. در Windows در صورت نیاز یک‌بار `dotnet dev-certs https --trust` را اجرا کنید. در IAM: `npm ci && npm run build`؛ در CorePlatform: `npm ci && npm run build && npm run build:portal`. در ریشه PerTime:

```sh
dotnet restore --locked-mode
dotnet build apps/backend/src/Hosts/PerTime.Api --no-restore
cd apps/web
npm ci
npm run build
cd ../..
node scripts/core-platform-sso.mjs ../IAM ../CorePlatform
```

این runner نمونه داده مصنوعی کاملاً جدا می‌سازد و Imbria، سرویس Notification و Portal واقعی CorePlatform و API/PWA واقعی PerTime را فقط روی loopback اجرا می‌کند. مسیر فایل اعتبار ورود موقت را در ترمینال نشان می‌دهد؛ تا پایان اجرای برنامه معتبر است و بعد حذف می‌شود. هیچ داده یا رمز حساب واقعی استفاده نمی‌شود.

1. CorePlatform: `http://127.0.0.1:18095`، ورود با Imbria.
2. PerTime: `https://localhost:18443` در همان مرورگر؛ پنل مشتری/کسب‌وکار/مدیر و دکمه ورود با حساب مرکزی.
3. در اولین ورود به هر محصول، رضایت دسترسی محصول را تأیید کنید. احراز هویت همان Tenant نباید دوباره رمز بخواهد. نشست هر پنل مستقل است.
4. هنگام خروج از PerTime، نشست همان پنل بسته می‌شود؛ خروج سراسری Imbria نیست. نشست مرکزی می‌تواند ورود بعدی را آسان کند.

برای آزمون خودکار (پس از نصب مرورگر Playwright در CorePlatform)، به آرگومان‌های بالا `--verify` اضافه کنید. در صورت نیاز مسیر Chromium را با `PERTIME_BROWSER_EXECUTABLE` مشخص کنید. این آزمون صرفاً HTTPS localhost مصنوعی را در مرورگر می‌پذیرد، نه در backchannel.

## معماری و محدودیت

OIDC Authorization Code + PKCE، state/correlation، nonce و اعتبارسنجی RS256/JWKS/issuer/audience/expiry توسط middleware استاندارد ASP.NET Core؛ مبادله محرمانه کد با client_secret_basic در سرور. پروفایل مرکزی باید issuer، subject، Tenant و OAuth Client دقیق را داشته باشد؛ دسترسی `pertime.customer`، `pertime.provider` یا `pertime.admin` و سیاست پلن مرکزی بررسی می‌شود. نگاشت شناسه مرکزی به شناسه محلی فقط از طریق binding صریح حساب مصنوعی هنگام راه‌اندازی است، نه تشابه شماره موبایل، نام یا ایمیل. هیچ کاربر یا نقش محلی به‌صورت خودکار ایجاد نمی‌شود. کوکی‌های HttpOnly/Secure هر پنل حاوی شناسه نشست محلی‌اند؛ توکن مرکزی صرفاً در حافظه محدود سرور با عمر حداکثر سه دقیقه و کمتر از expiry مرکزی باقی می‌ماند. بررسی آنلاین در درخواست‌ها و ارسال‌های WebSocket انجام می‌شود. در حالت SSO هیچ endpoint ورود OTP/رمز محلی مصرف نمی‌شود.

این روش مخصوص پذیرش و ارائه محلی است: فقط Development، SQLite تازه و مجزا، loopback، و بدون هیچ SMS، Web Push، پرداخت واقعی یا داده عملیاتی. حالت سابق بدون پرچم LocalSso بدون تغییر است. برای نصب سازمانی، ذخیره پایدار binding و نشست سمت سرور، مدیریت کلید/سکرت، HTTPS و مهاجرت/تأیید کاربران واقعی باید جداگانه طراحی و تأیید شوند. رفتارهای عملیاتی یا production ادعا نمی‌شود.
