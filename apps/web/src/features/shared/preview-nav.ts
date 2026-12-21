import { Component, Input } from '@angular/core';
import { RouterLink } from '@angular/router';

type Tab={key:string;label:string;icon:string};
const home:Tab={key:'home',label:'خانه',icon:'M3 10 12 3l9 7v11h-6v-7H9v7H3z'};
const messages:Tab={key:'notifications',label:'اعلان‌ها',icon:'M3 4h18v13H9l-6 4z'};
const profile:Tab={key:'profile',label:'پروفایل',icon:'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8 M4 21v-2a8 8 0 0 1 16 0v2'};
const customerTabs:Tab[]=[
  {key:'home',label:'خانه',icon:'M3 8 12 2l9 6-2 12H5z M9 15q3 3 6 0'},
  {key:'businesses',label:'کسب‌وکارها',icon:'M12 21a9 9 0 1 1 9-9 M12 6v6l4 2 M15 16v6l6-3z'},
  {key:'notifications',label:'اعلان‌ها',icon:'M14 4a8 8 0 1 0-5 15l-4 2 1-5 M14 10a6 6 0 0 1 6 8l2 3-4-1a6 6 0 1 1-4-10z'},
  {key:'profile',label:'پروفایل',icon:'M12 10a4 4 0 1 0 0-8 4 4 0 0 0 0 8 M4 19c0-4 4-6 8-6s8 2 8 6c0 3-16 3-16 0z'},
];
const providerTabs:Tab[]=[home,{key:'clients',label:'مشتریان',icon:'M9 10a3 3 0 1 0 0-6 3 3 0 0 0 0 6 M3 21v-3a6 6 0 0 1 12 0v3 M17 4a3 3 0 0 1 0 6 M18 14a5 5 0 0 1 3 5v2'},{key:'requests',label:'درخواست‌ها',icon:'M5 3h14v18H5z M8 8h8 M8 12h8 M8 16h5'},messages,profile];
@Component({selector:'pertime-preview-nav',imports:[RouterLink],template:`
<nav dir="rtl" aria-label="ناوبری اصلی" [class.floating]="floating" [class.customer-nav]="audience==='customer'">
  @for(tab of tabs;track tab.key){
    <a [routerLink]="'/' + audience + '/' + tab.key" [attr.aria-current]="tab.key===active?'page':null">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="tab.icon"/></svg><span>{{tab.label}}</span>
    </a>
  }
</nav>`,styles:[`
:host{display:block;color:#1c263e}
nav{position:fixed;z-index:5;inset-block-end:0;inset-inline-start:50%;transform:translateX(50%);width:min(100%,480px);box-sizing:border-box;display:flex;align-items:stretch;justify-content:space-around;gap:2px;background:#fff;box-shadow:0 -2px 12px #0001;padding:8px 4px max(8px,env(safe-area-inset-bottom));border-radius:16px 16px 0 0}
nav.floating{inset-block-end:max(12px,env(safe-area-inset-bottom));width:min(calc(100% - 32px),448px);border-radius:24px;padding:8px 4px}
a{display:grid;justify-items:center;align-content:center;gap:4px;flex:1;min-width:0;min-height:44px;text-align:center;text-decoration:none;color:inherit;font-size:clamp(10px,2.7vw,12px);line-height:1.35;padding:2px;box-sizing:border-box}
a[aria-current=page]{color:var(--accent,#008b89);font-weight:700}a:focus-visible{outline:2px solid #008b89;outline-offset:2px;border-radius:8px}svg{width:24px;height:24px;fill:none;stroke:currentColor;stroke-width:1.6;stroke-linecap:round;stroke-linejoin:round}span{overflow-wrap:anywhere}
.customer-nav a{color:#757980;position:relative;padding-block-end:10px}.customer-nav a[aria-current=page]{color:#008b89}.customer-nav a[aria-current=page]::after{content:'';position:absolute;inset-block-end:0;inline-size:15px;block-size:5px;background:#bce9e8;border-radius:6px}
`]})
export class PreviewNav {
  @Input({required:true}) audience:'customer'|'provider'='customer';
  @Input({required:true}) active='';
  @Input() floating=false;
  get tabs():Tab[]{return this.audience==='customer'?customerTabs:providerTabs;}
}
