import { Component,computed,DestroyRef,effect,inject,signal } from '@angular/core';
import { ReactiveFormsModule,FormControl } from '@angular/forms';
import { ActivatedRoute,RouterLink } from '@angular/router';
import { OperationsApi } from '../../live/operations-api';
import { WorkspaceApi } from '../../live/workspace-api';
import { BookingRealtime } from '../../bookings/infrastructure/booking-realtime';
import { PreviewNav } from '../../shared/preview-nav';
import { MobilePageHeader } from '../../shared/mobile-page-header';
import { parseDay,jalaliFormat } from '../../shared/domain/jalali-date';
interface Notice {id:number|string;message?:string;kind:string;action:string;businessName:string;service:string;date:string;createdUtc:string;isRead:boolean}
@Component({selector:'pertime-notifications-panel',imports:[ReactiveFormsModule,RouterLink,PreviewNav,MobilePageHeader],templateUrl:'./notifications-panel.html',styleUrl:'./notifications-panel.scss'})
export class NotificationsPanel {
 private readonly api=inject(WorkspaceApi);private readonly operations=inject(OperationsApi);readonly local=signal(true);
 readonly role=inject(ActivatedRoute).snapshot.data['role'] as 'customer'|'provider';
 readonly busy=signal(false);readonly error=signal('');readonly connected=signal(false);readonly notices=signal<Notice[]>([]);readonly onlyUnread=signal(false);
 readonly enabled=new FormControl(true,{nonNullable:true});readonly days=new FormControl(3,{nonNullable:true});
 readonly labels:Record<string,string>={created:'درخواست نوبت جدید',rescheduled:'تغییر نوبت',accepted:'تأیید نوبت',rejected:'رد درخواست',cancelled:'لغو نوبت',due:'یادآوری موعد مراجعه',appointment_due:'یادآوری نوبت',capacity_open:'ظرفیت نوبت باز شد',relationship_invite:'درخواست عضویت جدید',relationship_granted:'عضویت مشتری تأیید شد',relationship_rejected:'درخواست عضویت رد شد',relationship_revoked:'رضایت مشتری لغو شد',relationship_customer_granted:'عضویت شما تأیید شد',relationship_customer_rejected:'درخواست ارتباط رد شد',relationship_customer_revoked:'رضایت شما لغو شد'};
 readonly visible=computed(()=>this.notices().filter(n=>!this.onlyUnread()||!n.isRead));readonly count=computed(()=>this.notices().filter(n=>!n.isRead).length);
 readonly number=new Intl.NumberFormat('fa-IR');
 private readonly realtime=inject(BookingRealtime);
 private readonly destroyRef=inject(DestroyRef);
 private readonly realtimePending=signal(false);
 private destroyed=false;
 constructor(){
   effect(()=>{if(this.realtimePending()&&!this.busy())queueMicrotask(()=>void this.refreshRealtime());});
   void this.load();
   const unsubscribe=this.realtime.subscribe(this.role,()=>this.realtimePending.set(true));
   this.destroyRef.onDestroy(()=>{this.destroyed=true;unsubscribe();});
 }
 private async refreshRealtime(){
   if(this.destroyed||this.busy()||!this.realtimePending())return;
   this.realtimePending.set(false);
   if(!this.connected()){await this.load();return;}
   this.busy.set(true);
   try{if(this.local())this.notices.set(await this.api.get<Notice[]>('/notifications'));else await this.loadOperations();}
   catch{if(!this.destroyed)this.error.set('سرویس اعلان‌ها در دسترس نیست؛ ورود خود را بررسی کنید.');}
   finally{this.busy.set(false);}
 }
 format(d:string){if(d.includes('T'))return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeZone:'Asia/Tehran'}).format(new Date(d));const date=parseDay(d);return date?jalaliFormat.format(date):'—';}
 async load(){if(this.busy())return;this.busy.set(true);this.error.set('');try{const status=await this.api.status();this.local.set(status.workspace===true);if(!this.local()){
    await this.loadOperations();this.connected.set(true);return;
  }this.connected.set(true);this.notices.set(await this.api.get<Notice[]>('/notifications'));if(this.role==='customer'){const p=await this.api.get<{enabled:boolean;days:number}>('/customer/reminder-preferences');this.enabled.setValue(p.enabled);this.days.setValue(p.days);}}catch{this.error.set('سرویس اعلان‌ها در دسترس نیست؛ ورود خود را بررسی کنید.');}finally{this.busy.set(false);}}
 private async loadOperations(){
    const rows=await this.operations.list<{id:string;kind:string;message:string;createdUtc:string;readUtc:string|null}>('/'+this.role+'/notifications');
    this.notices.set(rows.map(n=>({id:n.id,kind:n.kind,action:n.kind==='recurring_due'?'due':n.kind.replace(/^booking_(customer|provider)_/,''),message:n.message,businessName:'',service:'',date:n.createdUtc,createdUtc:n.createdUtc,isRead:n.readUtc!==null})));
  }
  async simulate(){if(this.local())await this.mutate('/notifications/simulate',{});else await this.load();}
 async mark(n:Notice){
    if(n.isRead||this.busy())return;
    if(this.local())await this.mutate('/notifications/'+n.id+'/read',{});
    else{this.busy.set(true);this.error.set('');try{await this.operations.post('/'+this.role+'/notifications/'+encodeURIComponent(String(n.id))+'/read',{});await this.loadOperations();}catch{this.error.set('ثبت وضعیت اعلان ناموفق بود.');}finally{this.busy.set(false);}}
  }
 async preferences(){const days=this.days.value;if(Number.isInteger(days)&&days>=1&&days<=30)await this.mutate('/customer/reminder-preferences',{enabled:this.enabled.value,days});}
 private async mutate(path:string,body:object){if(this.busy()||!this.connected())return;this.busy.set(true);this.error.set('');try{await this.api.post(path,body);this.notices.set(await this.api.get<Notice[]>('/notifications'));}catch{this.error.set('ثبت یا دریافت اعلان ناموفق بود.');}finally{this.busy.set(false);}}
}
