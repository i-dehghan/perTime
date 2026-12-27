// Pure preview models. No real businesses, geocoding or availability service.
import type { GeoPoint } from '../../shared/domain/iran-map-model';
export type OpeningInterval = Readonly<{ start: string; end: string }>;
export type Business = Readonly<{
  id: string;
  categoryId: string;
  name: string;
  serviceIds: readonly number[];
  cover: string | null;
  address: string;
  location: GeoPoint; // Synthetic coordinate for map preview, never a verified venue.
  ratingCounts: readonly number[]; // Ordered from five stars to one star.
  hours: readonly (readonly OpeningInterval[])[]; // Saturday through Friday.
}>;
export type BusinessCard = Business & { categoryName: string; services: readonly { id: number; name: string }[] };
export type CustomerVisit = { id: number; businessId: string; serviceId: number; serviceName: string; date: Date; time: string; status: 'active' | 'cancelled' };
export type CustomerReview = { id: number; businessId: string; name: string; stars: number; comment: string };
export type DateFilter = 'all' | 'today' | 'week';
export type StatusFilter = 'all' | CustomerVisit['status'];
export const weekdays = ['شنبه', 'یکشنبه', 'دوشنبه', 'سه‌شنبه', 'چهارشنبه', 'پنجشنبه', 'جمعه'] as const;
export const defaultBusinessId = 'car-1';
const artwork = 'figma/businesses/';
function demoHours(start: string, end: string, second?: OpeningInterval): readonly (readonly OpeningInterval[])[] {
  return Array.from({ length: 7 }, (_, index) => index === 6 ? [] : index === 5 || !second ? [{ start, end }] : [{ start, end }, second]);
}
export const demoBusinesses: readonly Business[] = [
  { id: 'beauty-1', categoryId: '1', name: 'سالن نمونه آرا', serviceIds: [10, 11], cover: artwork+'beauty.webp', address: 'تهران، نشانی آزمایشی ۱', location: {lat:35.6892,lng:51.3890}, ratingCounts: [8,4,2,1,1], hours: demoHours('09:00','13:00',{start:'15:00',end:'19:00'}) },
  { id: 'beauty-2', categoryId: '1', name: 'سالن نمونه سپید', serviceIds: [10, 12], cover: artwork+'interior.webp', address: 'تهران، نشانی آزمایشی ۲', location: {lat:35.6990,lng:51.4050}, ratingCounts: [12,3,1,0,0], hours: demoHours('10:00','18:00') },
  { id: 'car-1', categoryId: '2', name: 'مرکز نمونه خودرو', serviceIds: [20, 21, 22], cover: null, address: 'تهران، نشانی آزمایشی ۳', location: {lat:35.6770,lng:51.3750}, ratingCounts: [8,4,2,1,1], hours: demoHours('08:00','13:00',{start:'15:00',end:'18:00'}) },
  { id: 'car-2', categoryId: '2', name: 'سرویس نمونه خودرو', serviceIds: [20, 23], cover: null, address: 'تهران، نشانی آزمایشی ۴', location: {lat:35.7150,lng:51.4220}, ratingCounts: [10,3,1,1,0], hours: demoHours('09:00','17:00') },
  { id: 'beauty-3', categoryId: '1', name: 'سالن نمونه باران', serviceIds: [11, 12], cover: artwork+'nails.webp', address: 'تهران، نشانی آزمایشی ۵', location: {lat:35.7020,lng:51.3600}, ratingCounts: [6,4,1,0,0], hours: demoHours('10:00','14:00',{start:'16:00',end:'20:00'}) },
  { id: 'car-3', categoryId: '2', name: 'تعمیرگاه نمونه نو', serviceIds: [21, 22, 23], cover: null, address: 'تهران، نشانی آزمایشی ۶', location: {lat:35.6610,lng:51.4180}, ratingCounts: [7,2,1,0,0], hours: demoHours('08:00','16:00') },
];
export function normalizeSearch(value: string): string {
  return value.normalize('NFKC').replace(/[يى]/g,'ی').replace(/ك/g,'ک').replace(/[\u200c\u200d]/g,' ').replace(/\s+/g,' ').trim().toLocaleLowerCase('fa');
}
export function filterBusinesses(businesses: readonly BusinessCard[], query: string, categoryId = '', savedIds?: readonly string[]): BusinessCard[] {
  const phrase = normalizeSearch(query);
  return businesses.filter(b => (!categoryId || b.categoryId === categoryId) &&
    (!savedIds || savedIds.includes(b.id)) && (!phrase || [b.name,b.categoryName,b.address,...b.services.map(s=>s.name)].some(value=>normalizeSearch(value).includes(phrase))));
}
export function resolveBusiness(businesses: readonly BusinessCard[], id: string | null): BusinessCard | undefined {
  return id === null ? businesses.find(b=>b.id===defaultBusinessId) ?? businesses[0] : businesses.find(b=>b.id===id);
}
export function forBusiness<T extends { businessId: string }>(items: readonly T[], businessId: string): T[] {
  return items.filter(item=>item.businessId===businessId);
}
export function businessRating(business: Business, reviews: readonly CustomerReview[]) {
  const counts = Array.from({length:5}, (_,i)=>business.ratingCounts[i]??0);
  for (const review of forBusiness(reviews,business.id)) {
    if (Number.isInteger(review.stars) && review.stars>=1 && review.stars<=5) counts[5-review.stars]++;
  }
  const count=counts.reduce((sum,n)=>sum+n,0);
  const score=count?counts.reduce((sum,n,i)=>sum+n*(5-i),0)/count:0;
  return {count,score,counts};
}
export function isBusinessOpen(business: Business, at: Date): boolean {
  const parts=new Intl.DateTimeFormat('en-US',{timeZone:'Asia/Tehran',weekday:'short',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).formatToParts(at);
  const get=(type: Intl.DateTimeFormatPartTypes)=>parts.find(p=>p.type===type)?.value??'';
  const day=['Sat','Sun','Mon','Tue','Wed','Thu','Fri'].indexOf(get('weekday'));
  const time=`${get('hour')}:${get('minute')}`;
  return (business.hours[day]??[]).some(i=>i.start<=time&&time<i.end);
}
export function seedCustomerVisits(now = new Date()): CustomerVisit[] {
  const seeds=[['car-1',20,'تعویض روغن',0],['beauty-1',11,'خدمات ناخن',3],['car-1',21,'فیلتر روغن',7],['beauty-2',10,'پیرایش مو',10]] as const;
  return seeds.map(([businessId,serviceId,serviceName,offset],index)=>{
    const date=new Date(now);date.setDate(date.getDate()+offset);date.setHours(12,0,0,0);
    return {id:index+1,businessId,serviceId,serviceName,date,time:'10:00',status:'active'};
  });
}
const localDay=(date:Date)=>date.getFullYear()*10000+(date.getMonth()+1)*100+date.getDate();
export function isInCurrentWeek(date: Date, now: Date): boolean {
  const start=new Date(now);start.setDate(start.getDate()-(start.getDay()+1)%7);
  const end=new Date(start);end.setDate(end.getDate()+6);
  return localDay(date)>=localDay(start)&&localDay(date)<=localDay(end);
}
export function filterVisits(visits: readonly CustomerVisit[], businesses: readonly BusinessCard[], query: string, dateFilter: DateFilter, status: StatusFilter, now: Date): CustomerVisit[] {
  const terms=normalizeSearch(query).split(' ').filter(Boolean);
  return visits.filter(v=>{
    const b=businesses.find(item=>item.id===v.businessId);
    const dateMatches=dateFilter==='all'||(dateFilter==='today'?localDay(v.date)===localDay(now):isInCurrentWeek(v.date,now));
    return dateMatches&&(status==='all'||v.status===status)&&terms.every(term=>normalizeSearch([b?.name??'',b?.categoryName??'',v.serviceName].join(' ')).includes(term));
  }).sort((a,b)=>a.date.getTime()-b.date.getTime()||a.time.localeCompare(b.time)||a.id-b.id);
}
