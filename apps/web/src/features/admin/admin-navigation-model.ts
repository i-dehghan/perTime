/** Admin navigation is grouped by business capability rather than a flat list. */
interface AdminPage { key:string; title:string; icon:string }
const groups: readonly { title:string; pages:readonly AdminPage[] }[] = [
  { title: 'نمای کلی', pages: [{key:'dashboard',title:'داشبورد',icon:'home'}] },
  { title: 'مدیریت کسب‌وکار', pages: [
    {key:'users',title:'مشتریان',icon:'users'},
    {key:'businesses',title:'کسب‌وکارها',icon:'features'},
    {key:'categories',title:'دسته‌بندی‌ها',icon:'features'},
    {key:'services',title:'خدمات',icon:'features'},
    {key:'fields',title:'فیلدهای اختصاصی',icon:'settings'},
  ] },
  { title: 'عملیات', pages: [
    {key:'visits',title:'مراجعات',icon:'calendar'},
    {key:'bookings',title:'نوبت‌ها',icon:'calendar'},
    {key:'notifications',title:'اعلان‌ها',icon:'features'},
    {key:'settings',title:'تنظیمات یادآوری',icon:'settings'},
  ] },
  { title: 'مالی و پشتیبانی', pages: [
    {key:'subscriptions',title:'اشتراک و پلن‌ها',icon:'settings'},
    {key:'wallets',title:'کیف پول پیامکی',icon:'features'},
    {key:'financial-report',title:'گزارش مالی و پیامک',icon:'features'},
    {key:'support',title:'پشتیبانی',icon:'features'},
  ] },
];

export const adminNavigation = groups;
export const adminPages = groups.flatMap(group => [...group.pages]);
export function filterAdminNavigation(query: string) {
  const term = query.trim();
  return groups.map(group => ({title:group.title,pages:group.pages.filter(page=>page.title.includes(term))}))
    .filter(group=>group.pages.length>0);
}
