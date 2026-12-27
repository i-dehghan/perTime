import { BookingRealtime } from '../bookings/infrastructure/booking-realtime';
import { Component, input, inject, OnInit, OnDestroy, signal } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, timeout } from 'rxjs';
import { RouterLink } from '@angular/router';

@Component({
 selector:'pertime-mobile-page-header',imports:[RouterLink],
 template:`
 <header class="mobile-page-header" dir="rtl" [class.branded]="!title()">
   @if(title()){
     <a class="back" [routerLink]="back()" [queryParams]="backParams()" aria-label="بازگشت">
       <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
     </a><h1>{{title()}}</h1>
   }@else{
     <a class="brand" [routerLink]="'/'+role()+'/home'" aria-label="پرتایم">
       <img src="figma/logo-mark.png" width="32" height="32" alt="">
       <span class="wordmark" aria-hidden="true"></span>
     </a>
     <a class="mail" [routerLink]="'/'+role()+'/notifications'" aria-label="اعلان‌ها">
       <svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="3"/><path d="m4 7 8 6 8-6"/></svg>
       @if(unread()){<span class="unread-dot" aria-hidden="true"></span>}
     </a>
   }
 </header>`,
 styles:[`
 :host{display:block;min-inline-size:0}
 .mobile-page-header{display:flex;align-items:center;justify-content:flex-start;gap:8px;min-block-size:56px;padding:8px 16px;box-sizing:border-box;background:#fff;color:#27262c}
 .mobile-page-header.branded{justify-content:space-between}
 a{display:grid;place-items:center;flex:none;color:inherit;text-decoration:none}
 h1{font-size:16px;font-weight:500;line-height:1.55;margin:0;min-inline-size:0}
 .brand{display:flex;gap:7px;align-items:center;min-block-size:44px}
 .wordmark{display:block;inline-size:60px;block-size:25px;background:#1bc5bd;mask:url('/figma/customer-splash-wordmark.svg') center/contain no-repeat}
 .mail,.back{inline-size:44px;block-size:44px;border-radius:12px;background:#f2f2f3}
 .mail{border-radius:50%;position:relative}.unread-dot{position:absolute;inset-block-start:2px;inset-inline-start:2px;inline-size:11px;block-size:11px;border:2px solid #fff;background:#ff6b5a;border-radius:50%;box-sizing:border-box}
 .mail svg,.back svg{inline-size:22px;block-size:22px;fill:none;stroke:currentColor;stroke-width:1.65;stroke-linecap:round;stroke-linejoin:round}
 .back{background:#f6f6f6}
 a:focus-visible{outline:2px solid #009e9e;outline-offset:2px}
 `]
})
export class MobilePageHeader implements OnInit,OnDestroy {
 private readonly http=inject(HttpClient);
 readonly unread=signal(false);
 private timer?:ReturnType<typeof setInterval>;
 private readonly realtime=inject(BookingRealtime);
 private unsubscribe?:()=>void;
 private pending=false;
 private destroyed=false;
 private refreshing=false;
 ngOnInit(){if(!this.title()){void this.refreshUnread();this.unsubscribe=this.realtime.subscribe(this.role(),()=>{if(this.refreshing)this.pending=true;else void this.refreshUnread();});this.timer=setInterval(()=>{if(!document.hidden)void this.refreshUnread();},15000);}}
 ngOnDestroy(){this.destroyed=true;this.unsubscribe?.();if(this.timer!==undefined)clearInterval(this.timer);}
 private async refreshUnread(){
   if(this.destroyed||this.refreshing)return;
   this.refreshing=true;
   const role=this.role(),headers=new HttpHeaders({'X-PerTime-Panel':role});
   try{
     const status=await firstValueFrom(this.http.get<{workspace?:boolean}>('/api/v1/status',{headers}).pipe(timeout(8000)));
     const path=status.workspace?'/api/v1/workspace/notifications':'/api/v1/operations/'+role+'/notifications';
     const rows=await firstValueFrom(this.http.get<{isRead?:boolean;readUtc?:string|null}[]>(path,{headers}).pipe(timeout(8000)));
     if(!this.destroyed&&this.role()===role)this.unread.set(rows.some(r=>status.workspace?r.isRead===false:r.readUtc===null));
   }catch{if(!this.destroyed)this.unread.set(false);}
   finally{this.refreshing=false;if(this.pending&&!this.destroyed){this.pending=false;void this.refreshUnread();}}
 }
 readonly role=input.required<'customer'|'provider'>();
 readonly title=input('');
 readonly back=input('/');
 readonly backParams=input<Record<string,string>>({});
}
