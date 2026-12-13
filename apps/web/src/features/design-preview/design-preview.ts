import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

type Kind = 'list' | 'profile' | 'form' | 'chat' | 'schedule' | 'categories' | 'dashboard' | 'wallet' | 'details' | 'intro' | 'services' | 'scanner' | 'booking';
interface Screen { title: string; kind: Kind; frame: number; fields?: string[]; }
const customer: Record<string, Screen> = {
  details: {title:'جزئیات کسب‌وکار',kind:'details',frame:47},
  appointments: {title:'جزئیات کسب‌وکار',kind:'details',frame:49},
  reviews: {title:'نظرات',kind:'details',frame:50},
  booking: {title:'افزودن وقت جدید',kind:'booking',frame:49},
  scanner: {title:'اسکن کد',kind:'scanner',frame:62},
  businesses: {title:'کسب‌وکارها',kind:'categories',frame:46},
  messages: {title:'گفتگو',kind:'list',frame:51},
  contacts: {title:'انتخاب مخاطب',kind:'list',frame:52},
  chat: {title:'گفتگو',kind:'chat',frame:53},
  profile: {title:'پروفایل',kind:'profile',frame:56},
  edit: {title:'تغییر اطلاعات هویتی',kind:'form',frame:58,fields:['نام','نام خانوادگی']},
  requests: {title:'درخواست‌های من',kind:'list',frame:59},
  saved: {title:'کسب‌وکارهای نشان شده',kind:'categories',frame:60},
};
const provider: Record<string, Screen> = {
  home: {title:'داشبورد کسب‌وکار',kind:'dashboard',frame:18},
  onboarding: {title:'به پرتایم خوش آمدید',kind:'intro',frame:2},
  setup: {title:'اطلاعات هویتی',kind:'form',frame:13,fields:['نام','نام خانوادگی','نام کسب‌وکار','استان محل کار','شهر محل کار','آدرس محل کار']},
  category: {title:'دسته‌بندی کسب‌وکار',kind:'categories',frame:14},
  services: {title:'خدمات قابل ارائه',kind:'services',frame:16},
  edit: {title:'تغییر اطلاعات هویتی',kind:'form',frame:28,fields:['نام','نام خانوادگی','نام کسب‌وکار','استان محل کار','شهر محل کار','آدرس محل کار']},
  wallet: {title:'کیف پول',kind:'wallet',frame:29},
  recharge: {title:'افزایش موجودی',kind:'form',frame:29,fields:['مبلغ شارژ (ریال)']},
  contacts: {title:'انتخاب مخاطب',kind:'list',frame:26},
  chat: {title:'گفتگو',kind:'chat',frame:33},
  scanner: {title:'اسکن کد',kind:'scanner',frame:38},
  clients: {title:'مشتریان',kind:'list',frame:19},
  visit: {title:'ثبت مراجعه جدید',kind:'form',frame:20,fields:['انتخاب مشتری','تاریخ مراجعه','یادداشت','مراجعه بعدی']},
  history: {title:'تاریخچه مراجعات',kind:'list',frame:21},
  messages: {title:'گفتگو',kind:'list',frame:22},
  requests: {title:'درخواست‌ها',kind:'list',frame:23},
  profile: {title:'پروفایل',kind:'profile',frame:24},
  schedule: {title:'ساعات کاری',kind:'schedule',frame:17},
};
const demoNames = ['مخاطب نمونه ۱','مخاطب نمونه ۲','مخاطب نمونه ۳','مخاطب نمونه ۴'];
@Component({selector:'pertime-design-preview',imports:[RouterLink,ReactiveFormsModule],templateUrl:'./design-preview.html',styleUrl:'./design-preview.scss'})
export class DesignPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly search=new FormControl('',{nonNullable:true});
  readonly query=signal('');
  readonly filtered=computed(()=>demoNames.filter(n=>n.includes(this.query().trim())));
  readonly fields=(this.screen?.fields??[]).map(label=>({label,control:new FormControl('',{nonNullable:true})}));
  readonly draft=new FormControl('',{nonNullable:true});
  readonly messages=signal<string[]>([]);
  readonly notice=signal('');
  readonly categories=['آرایشی و بهداشتی','خدمات خودرو'];
  readonly selected=signal('');
  readonly introStep=signal(0);
  nextIntro(){this.introStep.update(i=>Math.min(2,i+1));}
  readonly introTitles=['یادآوری خدمات دوره‌ای','مدیریت زمان مراجعه','ارتباط با مشتریان'];
  readonly detailTab=signal(this.key==='reviews'?'reviews':this.key==='appointments'?'visits':'info');
  readonly saved=signal(false);
  readonly requestTab=signal('active');
  readonly requestTabs=[{key:'active',label:'فعال'},{key:'accepted',label:'تأیید شده'},{key:'closed',label:'بسته شده'}];
  readonly sampleRequests=[{id:1,name:'کسب‌وکار نمونه ۱',state:'active'},{id:2,name:'کسب‌وکار نمونه ۲',state:'accepted'},{id:3,name:'کسب‌وکار نمونه ۳',state:'closed'}];
  readonly visibleRequests=computed(()=>this.sampleRequests.filter(item=>item.state===this.requestTab()));
  readonly visitDays=[0,3,7,10].map((offset,index)=>({id:index+1,date:new Date(Date.now()+offset*86400000),status:index===0?'امروز':'در انتظار مراجعه'}));
  readonly selectedVisit=signal<number|null>(null);
  readonly formatDate=(date:Date)=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(date);
  readonly ratings=[5,4,3,2,1].map((stars,index)=>({stars,count:[8,4,2,1,1][index]}));
  readonly sampleReviews=[{id:1,name:'کاربر نمونه ۱',stars:5,comment:'از خدمات راضی بودم.'},{id:2,name:'کاربر نمونه ۲',stars:4,comment:'برخورد مناسب بود.'}];
  readonly rating=signal(0);
  readonly reviewText=new FormControl('',{nonNullable:true});
  readonly addedReviews=signal<{id:number;name:string;stars:number;comment:string}[]>([]);
  addReview(){if(!this.rating())return;this.addedReviews.update(items=>[...items,{id:Date.now(),name:'نظر آزمایشی شما',stars:this.rating(),comment:this.reviewText.value.trim()}]);this.rating.set(0);this.reviewText.reset();this.save();}

  readonly calendar = signal(new Date());
  readonly pickedDate = signal<Date | null>(null);
  readonly pickedTime = signal('');
  readonly slots = ['09:00','10:00','11:30','14:00','16:00'];
  readonly todayKey = this.dayKey(new Date());
  readonly calendarTitle = computed(() => new Intl.DateTimeFormat('fa-IR-u-ca-persian',{year:'numeric',month:'long'}).format(this.calendar()));
  readonly calendarCells = computed(() => {
    const cursor = new Date(this.calendar()); cursor.setHours(12,0,0,0);
    const month = this.monthKey(cursor);
    while (this.monthKey(new Date(cursor.getFullYear(),cursor.getMonth(),cursor.getDate()-1,12))===month) cursor.setDate(cursor.getDate()-1);
    const cells: (Date|null)[] = Array.from({length:(cursor.getDay()+1)%7},()=>null);
    while(this.monthKey(cursor)===month){cells.push(new Date(cursor));cursor.setDate(cursor.getDate()+1);}
    return cells;
  });
  private monthKey(date:Date){return new Intl.DateTimeFormat('en-u-ca-persian',{year:'numeric',month:'numeric'}).format(date);}
  dayKey(date:Date){return date.getFullYear()*10000+(date.getMonth()+1)*100+date.getDate();}
  dayLabel(date:Date){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{day:'numeric'}).format(date);}
  moveMonth(direction:number){const d=new Date(this.calendar());const month=this.monthKey(d);do{d.setDate(d.getDate()+direction);}while(this.monthKey(d)===month);this.calendar.set(d);}
  chooseDay(date:Date){if(this.dayKey(date)<this.todayKey)return;this.pickedDate.set(date);this.pickedTime.set('');this.notice.set('');}
  readonly bookingPreview=signal<{date:Date,time:string}|null>(null);
  confirmBooking(){const date=this.pickedDate();const time=this.pickedTime();if(!date||!this.slots.includes(time)||this.dayKey(date)<this.todayKey)return;this.bookingPreview.set({date,time});this.notice.set('وقت آزمایشی ثبت شد؛ رزرو واقعی انجام نشده است.');}
  readonly selectedService=signal<string|null>(null);
  readonly hoursExpanded=signal(false);
  readonly historyExpanded=signal(false);
  readonly sampleHistory=[{id:1,date:new Date(2026,8,15,12),service:'تعویض روغن'},{id:2,date:new Date(2026,5,15,12),service:'فیلتر روغن'}];
  readonly services=['تعویض روغن','فیلتر روغن','فیلتر هوا','فیلتر کابین'];
  readonly selectedServices=signal<string[]>([]);
  toggleService(name:string){this.selectedServices.update(items=>items.includes(name)?items.filter(item=>item!==name):[...items,name]);}
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly nextRoute:Record<string,string>={setup:'/provider/category',category:'/provider/services',services:'/provider/schedule',schedule:'/provider/home'};

  readonly days=['شنبه','یکشنبه','دوشنبه','سه‌شنبه','چهارشنبه','پنجشنبه','جمعه'].map(label=>({label,enabled:new FormControl(false,{nonNullable:true}),start:new FormControl('09:00',{nonNullable:true}),end:new FormControl('17:00',{nonNullable:true})}));
  readonly tabs=this.role==='customer'?[{key:'home',label:'خانه'},{key:'businesses',label:'کسب‌وکارها'},{key:'messages',label:'گفتگو'},{key:'profile',label:'پروفایل'}]:[{key:'home',label:'خانه'},{key:'clients',label:'مشتریان'},{key:'requests',label:'درخواست‌ها'},{key:'messages',label:'گفتگو'},{key:'profile',label:'پروفایل'}];
  send(){const value=this.draft.value.trim();if(value){this.messages.update(items=>[...items,value]);this.draft.reset();}}
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
@Component({selector:'pertime-frame-gallery',imports:[RouterLink],template:`<main dir="rtl"><h1>مرجع طراحی پرتایم</h1><p>۶۳ خروجی تصویری فیگما؛ این تصاویر جایگزین صفحات عملیاتی نیستند.</p><a routerLink="/">بازگشت به برنامه</a><nav><button type="button" (click)="select(0)">همه</button><button type="button" (click)="select(1)">خدمات‌دهنده (۰–۳۸)</button><button type="button" (click)="select(2)">مشتری (۳۹–۶۲)</button></nav><section>@for (frame of visible();track frame){<article><a [href]="url(frame)" target="_blank" rel="noopener"><img [src]="url(frame)" [alt]="'خروجی فیگما '+frame" loading="lazy"></a><p>فریم {{frame}}</p></article>}</section></main>`,styles:[`main{max-width:1100px;margin:auto;padding:20px;color:#1c263e}nav{display:flex;flex-wrap:wrap;gap:8px;margin:18px 0}button{font:inherit;padding:8px;cursor:pointer}section{display:grid;grid-template-columns:repeat(auto-fill,minmax(135px,1fr));gap:16px}article{border:1px solid #ddd;border-radius:12px;padding:8px;text-align:center}img{width:100%;height:270px;object-fit:contain;object-position:top}`]})
export class FrameGallery {
  readonly group=signal(0);
  readonly visible=computed(()=>Array.from({length:63},(_,i)=>i).filter(i=>this.group()===0||(this.group()===1?i<39:i>=39)));
  select(group:number){this.group.set(group);}
  url(frame:number){return `figma-reference/03.033${frame?'-'+frame:''}.png`;}
}
