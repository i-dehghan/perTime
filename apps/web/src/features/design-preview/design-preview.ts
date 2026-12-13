import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

type Kind = 'list' | 'profile' | 'form' | 'chat' | 'schedule' | 'categories' | 'dashboard' | 'wallet' | 'details' | 'intro' | 'services' | 'scanner';
interface Screen { title: string; kind: Kind; frame: number; fields?: string[]; }
const customer: Record<string, Screen> = {
  details: {title:'جزئیات کسب‌وکار',kind:'details',frame:47},
  appointments: {title:'وقت‌های من',kind:'list',frame:49},
  reviews: {title:'نظرات',kind:'details',frame:50},
  booking: {title:'افزودن وقت جدید',kind:'form',frame:49,fields:['تاریخ مراجعه','ساعت مراجعه']},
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
  readonly detailTab=signal(this.key==='reviews'?'reviews':'info');
  readonly saved=signal(false);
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
