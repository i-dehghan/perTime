import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { canonicalMobile, validVisitDates, type Client, type ServiceVisit } from './provider-client-model';

type Kind = 'list' | 'profile' | 'form' | 'chat' | 'schedule' | 'categories' | 'dashboard' | 'wallet' | 'details' | 'intro' | 'services' | 'scanner' | 'booking' | 'provider-clients';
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
  clients: {title:'مشتریان',kind:'provider-clients',frame:19},
  visit: {title:'ثبت مراجعه جدید',kind:'provider-clients',frame:20,fields:['انتخاب مشتری','تاریخ مراجعه','یادداشت','مراجعه بعدی']},
  history: {title:'تاریخچه مراجعات',kind:'provider-clients',frame:21},
  messages: {title:'گفتگو',kind:'list',frame:22},
  requests: {title:'درخواست‌ها',kind:'list',frame:23},
  profile: {title:'پروفایل',kind:'profile',frame:24},
  schedule: {title:'ساعات کاری',kind:'schedule',frame:17},
};
interface PreviewVisit { id:number; date:Date; time:string; status:'active'|'cancelled'; }
interface PreviewTicket { id:number; subject:string; messages:string[]; }
// In-memory preview only. No account data or network requests.
const previewVisits=signal<PreviewVisit[]>([0,3,7,10].map((offset,index)=>({id:index+1,date:new Date(Date.now()+offset*86400000),time:'10:00',status:'active'})));
const previewTickets=signal<PreviewTicket[]>([]);
const previewReminder=signal({enabled:true,days:3});
const providerClients = signal<Client[]>([{id:1,name:'مشتری نمونه ۱',mobile:'',confirmed:false},{id:2,name:'مشتری نمونه ۲',mobile:'',confirmed:false}]);
const providerVisits = signal<ServiceVisit[]>([]);
let nextClientId=3;
let nextServiceVisitId=1;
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
  readonly visitDays=previewVisits;
  readonly cancelId=signal<number|null>(null);
  readonly profilePanel=signal<'menu'|'reminders'|'support'>('menu');
  readonly reminderEnabled=new FormControl(previewReminder().enabled,{nonNullable:true});
  readonly reminderDays=new FormControl(previewReminder().days,{nonNullable:true});
  readonly tickets=previewTickets;
  readonly ticketSubject=new FormControl('',{nonNullable:true});
  readonly ticketBody=new FormControl('',{nonNullable:true});
  readonly ticketReply=new FormControl('',{nonNullable:true});
  readonly openTicket=signal<number|null>(null);
  readonly activeTicket=computed(()=>this.tickets().find(t=>t.id===this.openTicket()));
  saveReminder(){const days=this.reminderDays.value;if(!Number.isInteger(days)||days<1||days>30)return;previewReminder.set({enabled:this.reminderEnabled.value,days});this.save();}
  createTicket(){const subject=this.ticketSubject.value.trim(),body=this.ticketBody.value.trim();if(!subject||!body)return;const id=Date.now();this.tickets.update(items=>[...items,{id,subject,messages:[body]}]);this.openTicket.set(id);this.ticketSubject.reset();this.ticketBody.reset();}
  replyTicket(){const id=this.openTicket(),reply=this.ticketReply.value.trim();if(id===null||!reply)return;this.tickets.update(items=>items.map(t=>t.id===id?{...t,messages:[...t.messages,reply]}:t));this.ticketReply.reset();}
  cancelVisit(id:number){if(this.cancelId()!==id)return;this.visitDays.update(items=>items.map(v=>v.id===id?{...v,status:'cancelled'}:v));this.cancelId.set(null);this.save();}
  readonly editId=signal<number|null>(null);
  editVisit(id:number){const v=this.visitDays().find(item=>item.id===id&&item.status==='active');if(!v)return;this.editId.set(id);this.calendar.set(v.date);this.pickedDate.set(v.date);this.pickedTime.set(v.time);this.bookingPreview.set(null);this.notice.set('');}
  readonly editing=computed(()=>this.editId()!==null);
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
  confirmBooking(){const date=this.pickedDate();const time=this.pickedTime();if(!date||!this.slots.includes(time)||this.dayKey(date)<this.todayKey)return;const id=this.editId();if(id!==null){this.visitDays.update(items=>items.map(v=>v.id===id&&v.status==='active'?{...v,date,time}:v));this.editId.set(null);}else{this.visitDays.update(items=>[...items,{id:Date.now(),date,time,status:'active'}]);}this.bookingPreview.set({date,time});this.notice.set('وقت آزمایشی ثبت شد؛ رزرو واقعی انجام نشده است.');}
  readonly selectedService=signal<string|null>(null);
  readonly hoursExpanded=signal(false);
  readonly historyExpanded=signal(false);
  readonly sampleHistory=[{id:1,date:new Date(2026,8,15,12),service:'تعویض روغن'},{id:2,date:new Date(2026,5,15,12),service:'فیلتر روغن'}];
  readonly services=['تعویض روغن','فیلتر روغن','فیلتر هوا','فیلتر کابین'];
  readonly selectedServices=signal<string[]>([]);
  toggleService(name:string){this.selectedServices.update(items=>items.includes(name)?items.filter(item=>item!==name):[...items,name]);}
  readonly providerPanel=signal<'list'|'add'|'confirm'|'detail'|'visit'|'history'>(this.key==='visit'?'visit':this.key==='history'?'history':'list');
  readonly clients=providerClients;
  readonly clientVisits=providerVisits;
  readonly clientId=signal<number|null>(null);
  readonly activeClient=computed(()=>this.clients().find(c=>c.id===this.clientId()));
  readonly shownClients=computed(()=>this.clients().filter(c=>`${c.name} ${c.mobile}`.includes(this.query().trim())));
  readonly shownClientVisits=computed(()=>this.clientVisits().filter(v=>this.clientId()===null||v.clientId===this.clientId()).slice().sort((a,b)=>b.date.localeCompare(a.date)));
  readonly clientName=new FormControl('',{nonNullable:true});
  readonly clientMobile=new FormControl('',{nonNullable:true});
  readonly consent=new FormControl(false,{nonNullable:true});
  readonly visitClient=new FormControl<number|null>(null);
  readonly serviceName=new FormControl('',{nonNullable:true});
  readonly serviceDate=new FormControl(this.localDate(new Date()),{nonNullable:true});
  readonly nextDate=new FormControl('',{nonNullable:true});
  readonly mileage=new FormControl('',{nonNullable:true});
  readonly serviceNote=new FormControl('',{nonNullable:true});
  readonly providerEditId=signal<number|null>(null);
  readonly providerError=signal('');
  localDate(d:Date){return `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`;}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=new Date(value+'T12:00:00');return Number.isNaN(d.getTime())?'تاریخ نامعتبر':this.formatDate(d);}
  openProviderPanel(panel:'list'|'add'|'confirm'|'detail'|'visit'|'history'){this.providerError.set('');this.notice.set('');this.providerPanel.set(panel);}
  startAddClient(){this.clientName.reset();this.clientMobile.reset();this.consent.reset();this.openProviderPanel('add');}
  prepareClient(){const mobile=canonicalMobile(this.clientMobile.value);if(!mobile||!this.clientName.value.trim()){this.providerError.set('نام و شماره موبایل معتبر وارد کنید.');return;}if(this.clients().some(c=>c.mobile===mobile)){this.providerError.set('این شماره در فهرست نمونه موجود است.');return;}this.openProviderPanel('confirm');}
  confirmClient(){const mobile=canonicalMobile(this.clientMobile.value);const name=this.clientName.value.trim();if(!mobile||!name||!this.consent.value||this.clients().some(c=>c.mobile===mobile))return;const id=nextClientId++;this.clients.update(c=>[...c,{id,name,mobile,confirmed:false}]);this.clientMobile.reset();this.clientName.reset();this.consent.reset();this.openClient(id);this.notice.set('مشتری آزمایشی اضافه شد؛ شماره واقعاً تأیید نشده است.');}
  openClient(id:number){if(!this.clients().some(c=>c.id===id))return;this.clientId.set(id);this.openProviderPanel('detail');}
  clientLabel(id:number){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
  openHistory(){this.clientId.set(null);this.openProviderPanel('history');}
  startProviderVisit(id:number|null=null){this.providerEditId.set(null);this.visitClient.setValue(id);this.serviceName.reset();this.serviceDate.setValue(this.localDate(new Date()));this.nextDate.reset();this.mileage.reset();this.serviceNote.reset();this.openProviderPanel('visit');}
  editProviderVisit(v:ServiceVisit){this.providerEditId.set(v.id);this.visitClient.setValue(v.clientId);this.serviceName.setValue(v.service);this.serviceDate.setValue(v.date);this.nextDate.setValue(v.nextDate);this.mileage.setValue(v.mileage);this.serviceNote.setValue(v.note);this.openProviderPanel('visit');}
  saveProviderVisit(){const clientId=this.visitClient.value;const service=this.serviceName.value.trim();const date=this.serviceDate.value,nextDate=this.nextDate.value;const mileage=this.mileage.value.trim();if(clientId===null||!this.clients().some(c=>c.id===clientId)||!service){this.providerError.set('مشتری و نوع خدمت را مشخص کنید.');return;}if(!validVisitDates(date,nextDate,this.localDate(new Date()))){this.providerError.set('تاریخ مراجعه یا تاریخ مراجعه بعدی معتبر نیست.');return;}if(mileage&&!/^\d{1,9}$/.test(mileage)){this.providerError.set('کیلومتر باید عدد صحیح نامنفی باشد.');return;}const id=this.providerEditId()??nextServiceVisitId++;const visit={id,clientId,service,date,nextDate,mileage,note:this.serviceNote.value.trim()};this.clientVisits.update(items=>items.some(v=>v.id===id)?items.map(v=>v.id===id?visit:v):[...items,visit]);this.openClient(clientId);this.notice.set('مراجعه فقط در حافظه پیش‌نمایش ثبت شد.');}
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
