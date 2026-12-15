import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { canonicalMobile, validVisitDates, type Client, type ServiceVisit } from './provider-client-model';

import { JalaliPicker } from './jalali-picker';
import { PreviewNav } from '../shared/preview-nav';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf, fieldsOf, validateField, type DynamicField, type FieldSnapshot } from '../shared/preview-catalog-model';
import { isoDay, parseDay, jalaliFormat } from './jalali-date';

type Kind = 'list' | 'profile' | 'form' | 'chat' | 'schedule' | 'categories' | 'dashboard' | 'wallet' | 'details' | 'intro' | 'services' | 'scanner' | 'booking' | 'provider-clients' | 'provider-requests' | 'recharge';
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
  recharge: {title:'افزایش موجودی',kind:'recharge',frame:29,fields:['مبلغ شارژ (ریال)']},
  contacts: {title:'انتخاب مخاطب',kind:'list',frame:26},
  chat: {title:'گفتگو',kind:'chat',frame:33},
  scanner: {title:'اسکن کد',kind:'scanner',frame:38},
  clients: {title:'مشتریان',kind:'provider-clients',frame:19},
  visit: {title:'ثبت مراجعه جدید',kind:'provider-clients',frame:20,fields:['انتخاب مشتری','تاریخ مراجعه','یادداشت','مراجعه بعدی']},
  history: {title:'تاریخچه مراجعات',kind:'provider-clients',frame:21},
  messages: {title:'گفتگو',kind:'list',frame:22},
  requests: {title:'درخواست‌ها',kind:'provider-requests',frame:23},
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
interface LedgerEntry { id:number; amount:number; date:Date; kind:'credit'|'sms'; }
const ledger=signal<LedgerEntry[]>([]);
const bookingRequests=signal([{id:1,name:'مشتری نمونه ۱',date:new Date(Date.now()+86400000),time:'۱۰:۰۰',state:'pending'},{id:2,name:'مشتری نمونه ۲',date:new Date(Date.now()+172800000),time:'۱۱:۳۰',state:'pending'}]);
const workHours=signal<{enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}[]>(Array.from({length:7},()=>({enabled:false,start:'09:00',end:'13:00',second:false,start2:'15:00',end2:'18:00'})));
const businessDraft = signal<Record<string,string>>({});
const businessCategory = signal('');
const customerCategory = signal('2');
const businessServices = signal<string[]>([]);
const chatThreads = signal<Record<string,string[]>>({});
const demoNames = ['مخاطب نمونه ۱','مخاطب نمونه ۲','مخاطب نمونه ۳','مخاطب نمونه ۴'];
@Component({selector:'pertime-design-preview',imports:[RouterLink,ReactiveFormsModule,JalaliPicker,PreviewNav],templateUrl:'./design-preview.html',styleUrl:'./design-preview.scss'})
export class DesignPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly backPath=(()=>{
    const parents:Record<string,string> = this.role==='customer'
      ? {home:'/customer',details:'/customer/businesses',appointments:'/customer/details',reviews:'/customer/details',booking:'/customer/appointments',contacts:'/customer/messages',chat:'/customer/messages',edit:'/customer/profile',requests:'/customer/profile',saved:'/customer/profile'}
      : {home:'/provider',onboarding:'/provider',setup:'/provider/onboarding',category:'/provider/setup',services:'/provider/category',schedule:'/provider/profile',visit:'/provider/clients',history:'/provider/clients',recharge:'/provider/wallet',wallet:'/provider/profile',edit:'/provider/profile',contacts:'/provider/messages',chat:'/provider/messages'};
    return parents[this.key]??this.path+'/home';
  })();
  readonly activeTab=(()=>{
    const parents:Record<string,string>=this.role==='customer'?{details:'businesses',appointments:'businesses',reviews:'businesses',booking:'businesses',contacts:'messages',chat:'messages',edit:'profile',requests:'profile',saved:'profile'}:{visit:'clients',history:'clients',contacts:'messages',chat:'messages',edit:'profile',wallet:'profile',recharge:'profile',schedule:'profile'};
    return parents[this.key]??this.key;
  })();
  readonly search=new FormControl('',{nonNullable:true});
  readonly query=signal('');
  readonly filtered=computed(()=>demoNames.filter(n=>n.includes(this.query().trim())));
  readonly fields=(this.screen?.fields??[]).map(label=>({label,control:new FormControl(this.role==='provider' ? businessDraft()[label]??'' : '',{nonNullable:true})}));
  readonly draft=new FormControl('',{nonNullable:true});
  readonly contact=signal(this.route.snapshot.queryParamMap.get('contact') || 'مخاطب نمونه ۱');
  readonly messages=computed(()=>chatThreads()[this.role+':'+this.contact()]??[]);
  readonly notice=signal('');
  readonly categories=computed(()=>categoriesOf(previewData()));
  readonly selected=signal(this.role==='provider'?businessCategory():customerCategory());
  readonly selectedCategory=computed(()=>this.categories().find(row=>String(row.id)===this.selected()));
  chooseCategory(value:string){if(!this.categories().some(row=>String(row.id)===value))return;this.selected.set(value);if(this.role==='provider'&&businessCategory()!==value){businessCategory.set(value);businessServices.set([]);}else if(this.role==='customer')customerCategory.set(value);}
  readonly setupError=signal('');
  saveSetup(){if(this.fields.some(f=>!f.control.value.trim())){this.setupError.set('تمام اطلاعات را وارد کنید.');return;}this.setupError.set('');if(this.role==='provider'){businessDraft.set(Object.fromEntries(this.fields.map(f=>[f.label,f.control.value.trim()])));}this.save();}
  readonly introStep=signal(0);
  nextIntro(){this.introStep.update(i=>Math.min(2,i+1));}
  readonly introTitles=['خدماتت رو ثبت کن، بقیه‌ش با پرتایم','نه مشتری فراموش می‌کنه، نه خدمات عقب می‌افته','همیشه سر وقت، نه فراموشی، نه تأخیر'];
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
  editVisit(id:number){const v=this.visitDays().find(item=>item.id===id&&item.status==='active');if(!v)return;this.editId.set(id);this.bookingDate.setValue(isoDay(v.date));this.pickedDate.set(v.date);this.pickedTime.set(v.time);this.bookingPreview.set(null);this.notice.set('');}
  readonly editing=computed(()=>this.editId()!==null);
  readonly selectedVisit=signal<number|null>(null);
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly ratings=[5,4,3,2,1].map((stars,index)=>({stars,count:[8,4,2,1,1][index]}));
  readonly sampleReviews=[{id:1,name:'کاربر نمونه ۱',stars:5,comment:'از خدمات راضی بودم.'},{id:2,name:'کاربر نمونه ۲',stars:4,comment:'برخورد مناسب بود.'}];
  readonly rating=signal(0);
  readonly reviewText=new FormControl('',{nonNullable:true});
  readonly addedReviews=signal<{id:number;name:string;stars:number;comment:string}[]>([]);
  addReview(){if(!this.rating())return;this.addedReviews.update(items=>[...items,{id:Date.now(),name:'نظر آزمایشی شما',stars:this.rating(),comment:this.reviewText.value.trim()}]);this.rating.set(0);this.reviewText.reset();this.save();}

  readonly bookingDate = new FormControl('',{nonNullable:true});
  readonly pickedDate = signal<Date | null>(null);
  readonly pickedTime = signal('');
  readonly slots = ['09:00','10:00','11:30','14:00','16:00'];
  readonly todayKey = this.dayKey(new Date());
  dayKey(date:Date){return Number(isoDay(date).replace(/-/g,''));}
  chooseDayKey(value:string){const date=parseDay(value);if(date)this.chooseDay(date);}
  chooseDay(date:Date){if(this.dayKey(date)<this.todayKey)return;this.pickedDate.set(date);this.pickedTime.set('');this.notice.set('');}
  readonly bookingPreview=signal<{date:Date,time:string}|null>(null);
  confirmBooking(){const date=this.pickedDate();const time=this.pickedTime();if(!date||!this.slots.includes(time)||this.dayKey(date)<this.todayKey)return;const id=this.editId();if(id!==null){this.visitDays.update(items=>items.map(v=>v.id===id&&v.status==='active'?{...v,date,time}:v));this.editId.set(null);}else{this.visitDays.update(items=>[...items,{id:Date.now(),date,time,status:'active'}]);}this.bookingPreview.set({date,time});this.notice.set('وقت آزمایشی ثبت شد؛ رزرو واقعی انجام نشده است.');}
  readonly selectedService=signal<string|null>(null);
  readonly hoursExpanded=signal(false);
  readonly historyExpanded=signal(false);
  readonly sampleHistory=[{id:1,date:new Date(2026,8,15,12),service:'تعویض روغن'},{id:2,date:new Date(2026,5,15,12),service:'فیلتر روغن'}];
  readonly services=computed(()=>servicesOf(previewData(),customerCategory()).map(row=>row.values['name']));
  readonly selectedServices=businessServices;
  readonly availableServices=computed(()=>servicesOf(previewData(),businessCategory()));
  readonly validSelectedServices=computed(()=>this.availableServices().filter(row=>this.selectedServices().includes(String(row.id))));
  readonly upcomingVisits=computed(()=>this.clientVisits().filter(v=>v.nextDate>=this.todayIso).slice().sort((a,b)=>a.nextDate.localeCompare(b.nextDate)));
  readonly dashboardClients=computed(()=>this.clients().filter(c=>c.name.includes(this.query().trim())));
  toggleService(id:string){if(!this.availableServices().some(row=>String(row.id)===id))return;this.selectedServices.update(items=>items.includes(id)?items.filter(item=>item!==id):[...items,id]);}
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
  readonly visitCategory=signal(businessCategory());
  readonly visitService=new FormControl('',{nonNullable:true});
  readonly visitServiceName=signal('');
  readonly visitServiceOptions=computed(()=>servicesOf(previewData(),this.visitCategory()).filter(row=>this.visitCategory()!==businessCategory()||!this.selectedServices().length||this.selectedServices().includes(String(row.id))));
  readonly dynamicFields=signal<(DynamicField & {control:FormControl<string>})[]>(this.makeFields(fieldsOf(previewData(),businessCategory())));
  private makeFields(definitions:DynamicField[],snapshots:FieldSnapshot[]=[]){return definitions.map(f=>({...f,control:new FormControl(snapshots.find(x=>x.id===f.id)?.value??'',{nonNullable:true})}));}
  chooseVisitCategory(id:string){this.visitCategory.set(id);this.visitService.reset();this.dynamicFields.set(this.makeFields(fieldsOf(previewData(),id)));}
  readonly visitCategoryName=computed(()=> (previewData()['categories']??[]).find(row=>String(row.id)===this.visitCategory())?.values['name']??'دسته‌بندی نمونه');
  readonly serviceDate=new FormControl(this.localDate(new Date()),{nonNullable:true});
  readonly nextDate=new FormControl('',{nonNullable:true});
  readonly serviceNote=new FormControl('',{nonNullable:true});
  readonly providerEditId=signal<number|null>(null);
  readonly providerError=signal('');
  followingDay(value:string){const d=parseDay(value);if(!d)return '';d.setDate(d.getDate()+1);return isoDay(d);}
  localDate(d:Date){return isoDay(d);}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=parseDay(value);return d?this.formatDate(d):'تاریخ نامعتبر';}
  openProviderPanel(panel:'list'|'add'|'confirm'|'detail'|'visit'|'history'){this.providerError.set('');this.notice.set('');this.providerPanel.set(panel);}
  startAddClient(){this.clientName.reset();this.clientMobile.reset();this.consent.reset();this.openProviderPanel('add');}
  prepareClient(){const mobile=canonicalMobile(this.clientMobile.value);if(!mobile||!this.clientName.value.trim()){this.providerError.set('نام و شماره موبایل معتبر وارد کنید.');return;}if(this.clients().some(c=>c.mobile===mobile)){this.providerError.set('این شماره در فهرست نمونه موجود است.');return;}this.openProviderPanel('confirm');}
  confirmClient(){const mobile=canonicalMobile(this.clientMobile.value);const name=this.clientName.value.trim();if(!mobile||!name||!this.consent.value||this.clients().some(c=>c.mobile===mobile))return;const id=nextClientId++;this.clients.update(c=>[...c,{id,name,mobile,confirmed:false}]);this.clientMobile.reset();this.clientName.reset();this.consent.reset();this.openClient(id);this.notice.set('مشتری آزمایشی اضافه شد؛ شماره واقعاً تأیید نشده است.');}
  openClient(id:number){if(!this.clients().some(c=>c.id===id))return;this.clientId.set(id);this.openProviderPanel('detail');}
  clientLabel(id:number){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
  openHistory(){this.clientId.set(null);this.openProviderPanel('history');}
  startProviderVisit(id:number|null=null){this.providerEditId.set(null);this.visitClient.setValue(id);this.chooseVisitCategory(businessCategory());this.visitServiceName.set('');this.serviceDate.setValue(this.localDate(new Date()));this.nextDate.reset();this.serviceNote.reset();this.openProviderPanel('visit');}
  editProviderVisit(v:ServiceVisit){this.providerEditId.set(v.id);this.visitClient.setValue(v.clientId);this.visitCategory.set(v.categoryId);this.visitService.setValue(v.serviceId);this.visitServiceName.set(v.service);this.dynamicFields.set(this.makeFields(v.customFields,v.customFields));this.serviceDate.setValue(v.date);this.nextDate.setValue(v.nextDate);this.serviceNote.setValue(v.note);this.openProviderPanel('visit');}
  saveProviderVisit(){
    const clientId=this.visitClient.value;
    const previous=this.clientVisits().find(v=>v.id===this.providerEditId());
    const serviceId=previous?.serviceId??this.visitService.value;
    const service=previous?.service??this.visitServiceOptions().find(row=>String(row.id)===serviceId)?.values['name'];
    const categoryId=previous?.categoryId??this.visitCategory();
    const date=this.serviceDate.value,nextDate=this.nextDate.value;
    if(clientId===null||!this.clients().some(c=>c.id===clientId)||!service){this.providerError.set('مشتری، دسته‌بندی و نوع خدمت را مشخص کنید.');return;}
    if(!validVisitDates(date,nextDate,this.localDate(new Date()))){this.providerError.set('تاریخ مراجعه یا تاریخ مراجعه بعدی معتبر نیست.');return;}
    const customFields:FieldSnapshot[]=[];
    for(const field of this.dynamicFields()){
      const checked=validateField(field,field.control.value);
      if(!checked.valid){this.providerError.set('مقدار فیلد «'+field.label+'» معتبر نیست.');return;}
      customFields.push({id:field.id,label:field.label,type:field.type,required:field.required,options:[...field.options],value:checked.value});
    }
    const id=previous?.id??nextServiceVisitId++;
    const visit:ServiceVisit={id,clientId,service,serviceId,categoryId,date,nextDate,customFields,note:this.serviceNote.value.trim()};
    this.clientVisits.update(items=>items.some(v=>v.id===id)?items.map(v=>v.id===id?visit:v):[...items,visit]);
    this.openClient(clientId);this.notice.set('مراجعه فقط در حافظه پیش‌نمایش ثبت شد.');
  }
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly nextRoute:Record<string,string>={setup:'/provider/category',category:'/provider/services',services:'/provider/schedule',schedule:'/provider/home'};

  readonly todayIso=this.localDate(new Date());
  readonly ledger=ledger;
  readonly balance=computed(()=>this.ledger().reduce((sum,t)=>sum+t.amount,0));
  readonly transactionId=signal<number|null>(null);
  readonly ledgerFilter=signal('all');
  readonly shownLedger=computed(()=>this.ledger().filter(t=>this.ledgerFilter()==='all'||t.kind===this.ledgerFilter()));
  readonly money=(n:number)=>new Intl.NumberFormat('fa-IR').format(n);
  readonly charge=new FormControl('',{nonNullable:true});
  readonly chargeError=signal('');
  addCredit(){const raw=this.charge.value.trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d>='۰'?0x6f0:0x660)));const amount=Number(raw);if(!/^\d+$/.test(raw)||!Number.isSafeInteger(amount)||amount<=0||!Number.isSafeInteger(this.balance()+amount)){this.chargeError.set('مبلغ صحیح و مثبت وارد کنید.');return;}this.ledger.update(items=>[{id:(items[0]?.id??0)+1,amount,date:new Date(),kind:'credit'},...items]);this.charge.reset();this.chargeError.set('');this.notice.set('افزایش اعتبار آزمایشی ثبت شد؛ هیچ پرداخت واقعی انجام نشد.');}
  readonly bookingRequests=bookingRequests;
  readonly bookingFilter=signal('pending');
  readonly requestStates=[{key:'pending',label:'در انتظار'},{key:'accepted',label:'تأیید شده'},{key:'rejected',label:'رد شده'}];
  readonly shownBookings=computed(()=>this.bookingRequests().filter(x=>x.state===this.bookingFilter()));
  resolveRequest(id:number,state:'accepted'|'rejected'){this.bookingRequests.update(items=>items.map(x=>x.id===id&&x.state==='pending'?{...x,state}:x));this.notice.set('وضعیت درخواست آزمایشی تغییر کرد.');}
  readonly providerProfilePanel=signal<'menu'|'reviews'>('menu');
  readonly days=['شنبه','یکشنبه','دوشنبه','سه‌شنبه','چهارشنبه','پنجشنبه','جمعه'].map((label,i)=>{const d=workHours()[i];return {label,enabled:new FormControl(d.enabled,{nonNullable:true}),start:new FormControl(d.start,{nonNullable:true}),end:new FormControl(d.end,{nonNullable:true}),second:new FormControl(d.second,{nonNullable:true}),start2:new FormControl(d.start2,{nonNullable:true}),end2:new FormControl(d.end2,{nonNullable:true})};});
  readonly hoursError=signal('');
  saveHours(){const values=this.days.map(d=>({enabled:d.enabled.value,start:d.start.value,end:d.end.value,second:d.second.value,start2:d.start2.value,end2:d.end2.value}));const valid=(s:string)=>/^([01]\d|2[0-3]):[0-5]\d$/.test(s);if(values.some(d=>d.enabled&&(!valid(d.start)||!valid(d.end)||d.start>=d.end||(d.second&&(!valid(d.start2)||!valid(d.end2)||d.start2>=d.end2||d.end>d.start2))))){this.hoursError.set('بازه‌های کاری باید معتبر و بدون هم‌پوشانی باشند.');this.notice.set('');return;}workHours.set(values);this.hoursError.set('');this.save();}
  send(){const value=this.draft.value.trim();if(value){const key=this.role+':'+this.contact();chatThreads.update(items=>({...items,[key]:[...(items[key]??[]),value]}));this.draft.reset();}}
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
@Component({selector:'pertime-frame-gallery',imports:[RouterLink],template:`<main dir="rtl"><h1>مرجع طراحی پرتایم</h1><p>۶۳ خروجی تصویری فیگما؛ این تصاویر جایگزین صفحات عملیاتی نیستند.</p><a routerLink="/">بازگشت به برنامه</a><nav><button type="button" (click)="select(0)">همه</button><button type="button" (click)="select(1)">خدمات‌دهنده (۰–۳۸)</button><button type="button" (click)="select(2)">مشتری (۳۹–۶۲)</button></nav><section>@for (frame of visible();track frame){<article><a [href]="url(frame)" target="_blank" rel="noopener"><img [src]="url(frame)" [alt]="'خروجی فیگما '+frame" loading="lazy"></a><p>فریم {{frame}}</p></article>}</section></main>`,styles:[`main{max-width:1100px;margin:auto;padding:20px;color:#1c263e}nav{display:flex;flex-wrap:wrap;gap:8px;margin:18px 0}button{font:inherit;padding:8px;cursor:pointer}section{display:grid;grid-template-columns:repeat(auto-fill,minmax(135px,1fr));gap:16px}article{border:1px solid #ddd;border-radius:12px;padding:8px;text-align:center}img{width:100%;height:270px;object-fit:contain;object-position:top}`]})
export class FrameGallery {
  readonly group=signal(0);
  readonly visible=computed(()=>Array.from({length:63},(_,i)=>i).filter(i=>this.group()===0||(this.group()===1?i<39:i>=39)));
  select(group:number){this.group.set(group);}
  url(frame:number){return `figma-reference/03.033${frame?'-'+frame:''}.png`;}
}
