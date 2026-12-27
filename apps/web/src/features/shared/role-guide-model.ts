export type GuideRole = 'customer' | 'provider';
export interface GuideStep {
  title: string;
  description: string;
  action: string;
  route: string;
  tip: string;
}

// These are links to the real, authenticated product screens. The guide never
// creates records, makes requests, grants consent or submits payment.
const customerSteps: readonly GuideStep[] = [
  {
    title: 'درخواست عضویت را بررسی کنید',
    description: 'کسب‌وکار با شماره موبایل شما درخواست ارتباط می‌فرستد. در صفحه درخواست‌ها، نام کسب‌وکار را بررسی و در صورت تمایل درخواست را پذیرش کنید.',
    action: 'مشاهده درخواست‌های ارتباط',
    route: '/customer/relationships',
    tip: 'بدون رضایت شما ارتباط فعال نمی‌شود؛ هر زمان بخواهید می‌توانید رضایت را لغو کنید.',
  },
  {
    title: 'کسب‌وکارهای خود را پیدا کنید',
    description: 'پس از پذیرش درخواست، کسب‌وکار در فهرست شما نمایش داده می‌شود. از کارت کسب‌وکار، خدمات و ساعات کاری را بررسی کنید.',
    action: 'باز کردن فهرست کسب‌وکار',
    route: '/customer/businesses',
    tip: 'در این فهرست فقط کسب‌وکارهای دارای ارتباط فعال با حساب شما دیده می‌شوند.',
  },
  {
    title: 'نوبت دلخواهتان را رزرو کنید',
    description: 'کسب‌وکار و خدمت را انتخاب کنید، روز و بازه زمانی آزاد را مشخص کنید و درخواست نوبت را بفرستید. وضعیت تأیید را در نوبت‌های من ببینید.',
    action: 'رفتن به رزرو نوبت',
    route: '/customer/booking',
    tip: 'درخواست اولیه به معنای تأیید قطعی نوبت نیست.',
  },
  {
    title: 'کد پذیرش را هنگام مراجعه نشان دهید',
    description: 'در زمان مراجعه، کسب‌وکار را انتخاب و کد پذیرش یک‌بارمصرف خود را ایجاد کنید تا صاحب کسب‌وکار آن را بررسی کند.',
    action: 'باز کردن کد پذیرش',
    route: '/customer/check-in',
    tip: 'کد پذیرش کوتاه‌مدت و فقط برای همان کسب‌وکار معتبر است.',
  },
  {
    title: 'اعلان‌ها و یادآوری‌ها را دنبال کنید',
    description: 'تغییر وضعیت درخواست‌ها، پذیرش عضویت و یادآوری موعد خدمات را در اعلان‌های داخلی ببینید.',
    action: 'باز کردن صندوق اعلان',
    route: '/customer/notifications',
    tip: 'اعلان‌های داخلی وابسته به ارسال پیامک نیستند.',
  },
];
const providerSteps: readonly GuideStep[] = [
  {
    title: 'اطلاعات کسب‌وکار را ثبت کنید',
    description: 'نام و نام خانوادگی، نام کسب‌وکار، استان، شهر و نشانی محل کار را وارد و ذخیره کنید. سپس در صورت نیاز تصویر کسب‌وکار را انتخاب کنید.',
    action: 'باز کردن فرم اطلاعات',
    route: '/provider/setup',
    tip: 'تا ثبت کسب‌وکار، خدمات و برنامه کاری برای آن قابل تنظیم نیستند.',
  },
  {
    title: 'دسته‌بندی مناسب را تعیین کنید',
    description: 'کسب‌وکار را انتخاب کنید و دسته‌بندی متناسب با کار خود را ثبت کنید تا فیلدهای مراجعه و خدمات مرتبط نمایش داده شوند.',
    action: 'رفتن به انتخاب دسته',
    route: '/provider/category',
    tip: 'مثلاً پیرایش داماد نام خدمت است؛ نوع مدل مو، اگر در فرم مراجعه تعریف شده باشد، اطلاعاتی است که هنگام مراجعه ثبت می‌شود.',
  },
  {
    title: 'خدمات قابل ارائه را مدیریت کنید',
    description: 'نام خدمت، مثل پیرایش داماد، و تناوب مراجعه به روز را ثبت کنید. خدمات را می‌توانید فعال یا غیرفعال کنید. فیلدهای اطلاعات مراجعه (مثل نوع مدل مو) با نام خدمت متفاوت‌اند.',
    action: 'باز کردن تنظیمات خدمات',
    route: '/provider/services',
    tip: 'غیرفعال کردن خدمت، سوابق قبلی را حذف نمی‌کند.',
  },
  {
    title: 'روزها و ساعات کاری را مشخص کنید',
    description: 'روزهای فعال، ساعت شروع و پایان و بازه استراحت را تنظیم و ذخیره کنید. مشتریان فقط در زمان‌های آزاد و مجاز می‌توانند درخواست نوبت دهند.',
    action: 'رفتن به برنامه کاری',
    route: '/provider/schedule',
    tip: 'زمان‌های کاری را مطابق برنامه واقعی کسب‌وکار وارد کنید.',
  },
  {
    title: 'از مشتریان درخواست عضویت بگیرید',
    description: 'شماره موبایل مشتری را در صفحه ارتباط وارد و درخواست را ثبت کنید. پس از رضایت صریح مشتری، ارتباط فعال می‌شود و می‌توانید خدمات و مراجعه‌های او را مدیریت کنید.',
    action: 'باز کردن فرم ارتباط',
    route: '/provider/relationships',
    tip: 'تأیید یا رد درخواست در اعلان‌ها دیده می‌شود؛ پیش از تأیید، اطلاعات خصوصی مشتری در دسترس نیست.',
  },
  {
    title: 'نوبت‌ها و پذیرش مشتری را مدیریت کنید',
    description: 'درخواست‌های نوبت را از داشبورد بررسی و تأیید یا رد کنید. هنگام مراجعه نیز از بخش پذیرش مشتری با QR، کد معتبر همان کسب‌وکار را بررسی کنید.',
    action: 'رفتن به فهرست درخواست‌ها',
    route: '/provider/requests',
    tip: 'برای پذیرش مشتری، گزینه «پذیرش مشتری با QR» در پروفایل کسب‌وکار قرار دارد.',
  },
];
export const guideSteps = (role: GuideRole): readonly GuideStep[] => role==='provider'?providerSteps:customerSteps;
export const guideDismissKey = (role: GuideRole) => 'pertime.guide.v1.'+role;
export const guideProgress = (index: number,count: number) => count>0?Math.round((Math.min(Math.max(index,0),count-1)+1)*100/count):0;

// Versioned, per-account and per-role local preference. Only an opaque SHA-256
// digest of the authenticated opaque ID is stored, not a mobile, name or token.
export async function guideAccountKey(role:GuideRole,accountId:string):Promise<string>{
  if(!accountId||!globalThis.crypto?.subtle)throw new Error('Guide identity unavailable');
  const bytes=new TextEncoder().encode('pertime.guide.v2:'+role+':'+accountId);
  const digest=await globalThis.crypto.subtle.digest('SHA-256',bytes);
  return 'pertime.guide.v2.'+role+'.'+Array.from(new Uint8Array(digest),byte=>byte.toString(16).padStart(2,'0')).join('');
}
