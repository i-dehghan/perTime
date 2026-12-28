import { Component,computed,DestroyRef,effect,inject,signal } from '@angular/core';
import { ReactiveFormsModule,FormControl } from '@angular/forms';
import { ActivatedRoute,RouterLink } from '@angular/router';
import { InboxUseCases,type NoticeCommand } from '../application/notification-use-cases';
import { NOTIFICATION_PORT } from '../infrastructure/http-notification-port';
import type { Notice } from '../domain/notices';
import { BookingRealtime } from '../../bookings/infrastructure/booking-realtime';
import { PreviewNav } from '../../shared/ui/preview-nav';
import { MobilePageHeader } from '../../shared/ui/mobile-page-header';
import { parseDay,jalaliFormat } from '../../shared/domain/jalali-date';
@Component({selector:'pertime-notifications-panel',imports:[ReactiveFormsModule,RouterLink,PreviewNav,MobilePageHeader],templateUrl:'./notifications-panel.html',styleUrl:'./notifications-panel.scss'})
export class NotificationsPanel {
 private readonly useCases=new InboxUseCases(inject(NOTIFICATION_PORT));readonly local=signal(true);
 readonly role=inject(ActivatedRoute).snapshot.data['role'] as 'customer'|'provider';
 readonly busy=signal(false);readonly error=signal('');readonly connected=signal(false);readonly notices=signal<Notice[]>([]);readonly onlyUnread=signal(false);
 readonly enabled=new FormControl(true,{nonNullable:true});readonly days=new FormControl(3,{nonNullable:true});
 readonly labels:Record<string,string>={created:'درخواست نوبت جدید',rescheduled:'تغییر نوبت',accepted:'تأیید نوبت',rejected:'رد درخواست',cancelled:'لغو نوبت',due:'یادآوری موعد مراجعه',appointment_due:'یادآوری نوبت',capacity_open:'ظرفیت نوبت باز شد',relationship_request:'درخواست عضویت از مشتری',relationship_invite:'درخواست عضویت جدید',relationship_granted:'عضویت مشتری تأیید شد',relationship_rejected:'درخواست عضویت رد شد',relationship_revoked:'رضایت مشتری لغو شد',relationship_customer_granted:'عضویت شما تأیید شد',relationship_customer_rejected:'درخواست ارتباط رد شد',relationship_customer_revoked:'رضایت شما لغو شد'};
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
   try{this.notices.set(await this.useCases.read(this.local(),this.role));}
   catch{if(!this.destroyed)this.error.set('سرویس اعلان‌ها در دسترس نیست؛ ورود خود را بررسی کنید.');}
   finally{this.busy.set(false);}
 }
 format(d:string){if(d.includes('T'))return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeZone:'Asia/Tehran'}).format(new Date(d));const date=parseDay(d);return date?jalaliFormat.format(date):'—';}
 async load(){if(this.busy())return;this.busy.set(true);this.error.set('');try{
    this.local.set(await this.useCases.isLocal());
    if(this.local())this.connected.set(true);
    this.notices.set(await this.useCases.read(this.local(),this.role));this.connected.set(true);
    if(this.local()&&this.role==='customer'){const p=await this.useCases.recurringPreferences();this.enabled.setValue(p.enabled);this.days.setValue(p.days);}
  }catch{this.error.set('سرویس اعلان‌ها در دسترس نیست؛ ورود خود را بررسی کنید.');}finally{this.busy.set(false);}}
 async simulate(){if(this.local())await this.mutate({kind:'simulate'});else await this.load();}
 async mark(n:Notice){
   if(n.isRead||this.busy())return;
   await this.mutate({kind:'mark-read',id:n.id},!this.local()?'ثبت وضعیت اعلان ناموفق بود.':undefined);
 }
 async preferences(){const days=this.days.value;if(Number.isInteger(days)&&days>=1&&days<=30)await this.mutate({kind:'preferences',value:{enabled:this.enabled.value,days}});}
 private async mutate(command:NoticeCommand,error='ثبت یا دریافت اعلان ناموفق بود.'){if(this.busy()||!this.connected())return;this.busy.set(true);this.error.set('');try{this.notices.set(await this.useCases.commit(this.local(),this.role,command));}catch{this.error.set(error);}finally{this.busy.set(false);}}
}
