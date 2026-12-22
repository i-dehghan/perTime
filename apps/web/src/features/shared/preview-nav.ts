import { Component, Input, OnInit, OnDestroy, inject, signal } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, timeout } from 'rxjs';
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
const providerTabs:Tab[]=[{key:'home',label:'مشتریان',icon:'M9 10a3 3 0 1 0 0-6 3 3 0 0 0 0 6 M3 21v-3a6 6 0 0 1 12 0v3 M17 4a3 3 0 0 1 0 6 M18 14a5 5 0 0 1 3 5v2'},{key:'requests',label:'درخواست‌ها',icon:'M5 3h14v18H5z M8 8h8 M8 12h8 M8 16h5'},messages,profile];
@Component({selector:'pertime-preview-nav',imports:[RouterLink],template:`
<nav dir="rtl" aria-label="ناوبری اصلی" [class.floating]="floating" [class.customer-nav]="audience==='customer'">
  @for(tab of tabs;track tab.key){
    <a [routerLink]="'/' + audience + '/' + tab.key" [attr.aria-current]="tab.key===(audience==='provider'&&active==='clients'?'home':active)?'page':null">
      <span class="tab-icon"><svg viewBox="0 0 24 24" aria-hidden="true"><path [attr.d]="tab.icon"/></svg>@if(tab.key==='notifications' && unread()>0){<i class="notification-badge" role="status" [attr.aria-label]="'اعلان خوانده‌نشده: '+number.format(unread())">{{number.format(unread()>99?99:unread())}}</i>}</span><span>{{tab.label}}</span>
    </a>
  }
</nav>`,styles:[`
:host{display:block;color:#1c263e}
nav{position:fixed;z-index:5;inset-block-end:0;inset-inline-start:50%;transform:translateX(50%);width:min(100%,400px);box-sizing:border-box;display:flex;align-items:stretch;justify-content:space-around;gap:2px;background:#fff;box-shadow:0 -2px 12px #0001;padding:8px 4px max(8px,env(safe-area-inset-bottom));border-radius:16px 16px 0 0}
nav.floating{inset-block-end:max(12px,env(safe-area-inset-bottom));width:min(calc(100% - 32px),368px);border-radius:24px;padding:10px 4px 8px;min-block-size:78px;border:1px solid #ededed}
a{position:relative;display:grid;justify-items:center;align-content:center;gap:6px;flex:1;min-width:0;min-height:44px;text-align:center;text-decoration:none;color:#a6a6aa;font-size:clamp(10px,2.7vw,12px);line-height:1.35;padding:2px;box-sizing:border-box}
a[aria-current=page]{color:#1c263e;font-weight:700}a[aria-current=page]::after{content:'';position:absolute;inset-block-end:0;inline-size:15px;block-size:5px;border-radius:5px;background:#dddfe3}a:focus-visible{outline:2px solid #008b89;outline-offset:2px;border-radius:8px}svg{width:24px;height:24px;fill:none;stroke:currentColor;stroke-width:1.6;stroke-linecap:round;stroke-linejoin:round}span{overflow-wrap:anywhere}
.tab-icon{position:relative;display:grid;place-items:center;inline-size:24px;block-size:24px;overflow:visible}.notification-badge{position:absolute;inset-block-start:-7px;inset-inline-end:-9px;min-inline-size:17px;block-size:17px;box-sizing:border-box;padding-inline:3px;display:grid;place-items:center;border:1px solid white;border-radius:20px;background:#d74941;color:white;font:700 10px/1 Vazirmatn,Tahoma,sans-serif;font-style:normal}
.customer-nav a{color:#a6a6aa;position:relative;padding-block-end:10px}.customer-nav a[aria-current=page]{color:#0baeb0}.customer-nav a[aria-current=page]::after{content:'';position:absolute;inset-block-end:0;inline-size:15px;block-size:5px;background:#bce9e8;border-radius:6px}
`]})
export class PreviewNav implements OnInit,OnDestroy {
  private readonly http=inject(HttpClient);
  readonly unread=signal(0);
  readonly number=new Intl.NumberFormat('fa-IR');
  private timer?:ReturnType<typeof setInterval>;
  private destroyed=false;
  private refreshing=false;
  @Input({required:true}) audience:'customer'|'provider'='customer';
  @Input({required:true}) active='';
  @Input() floating=false;
  get tabs():Tab[]{return this.audience==='customer'?customerTabs:providerTabs;}
  ngOnInit(){void this.refreshUnread();this.timer=setInterval(()=>{if(!document.hidden)void this.refreshUnread();},15000);}
  ngOnDestroy(){this.destroyed=true;if(this.timer!==undefined)clearInterval(this.timer);}
  private async refreshUnread(){
    if(this.refreshing||this.destroyed)return;
    const role=this.audience;
    this.refreshing=true;
    try{
      const headers=new HttpHeaders({'X-PerTime-Panel':role});
      const status=await firstValueFrom(this.http.get<{workspace?:boolean;ready?:boolean}>('/api/v1/status',{headers}).pipe(timeout(8000)));
      const path=status.workspace?'/api/v1/workspace/notifications':'/api/v1/operations/'+role+'/notifications';
      const notices=await firstValueFrom(this.http.get<{isRead?:boolean;readUtc?:string|null}[]>(path,{headers}).pipe(timeout(8000)));
      if(!this.destroyed&&this.audience===role)this.unread.set(notices.filter(n=>status.workspace?n.isRead===false:n.readUtc===null).length);
    }catch{if(!this.destroyed)this.unread.set(0);}
    finally{this.refreshing=false;}
  }
}
