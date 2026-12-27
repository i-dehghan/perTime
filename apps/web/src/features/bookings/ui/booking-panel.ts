import { Component,computed,effect,inject,input,signal,OnInit,DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl,ReactiveFormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { BookingReminderPanel } from '../../notifications/ui/booking-reminder-panel';
import { OperationsApi, OperationBusiness, OperationBooking } from '../../live/operations-api';
import { WorkspaceApi,NamedRow,ServiceRow } from '../../live/workspace-api';
import { BookingRealtime } from '../infrastructure/booking-realtime';
import { JalaliPicker } from '../../design-preview/jalali-picker';
import { persianTime,persianDigits,tehranClock,minuteTime,timeMinutes,bookingCandidates,overlapsOwnBooking,type TimeRange } from '../../shared/domain/persian-time-model';
import { parseDay,jalaliFormat,isoDay } from '../../shared/domain/jalali-date';
type BookingId=number|string;
interface Booking {id:BookingId;businessId:BookingId;businessName:string;serviceId:BookingId;service:string;date:string;start:string;end:string;status:string;customerName:string}
interface CapacityWatch {id:string;businessServiceId:string;serviceName:string;date:string;start:string;end:string;isActive:boolean;fulfilledUtc:string|null}
interface WorkDay {enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}
interface Options {isMuted?:boolean;services:{id:BookingId;name:string;durationMinutes?:number|null}[];schedule:{days:WorkDay[];holidays:string[];slotMinutes:number}}
@Component({selector:'pertime-booking-panel',imports:[ReactiveFormsModule,JalaliPicker,RouterLink,BookingReminderPanel],templateUrl:'./booking-panel.html',styles:[`:host{display:block}.booking-panel{display:grid;gap:1rem;padding:4px 0}.booking-panel h2,.booking-panel h3{margin:0}.booking-panel article,.booking-panel form{display:grid;gap:.85rem;border:1px solid #d5e0e0;border-radius:16px;padding:1rem;background:#fff}.booking-panel article{gap:.65rem}.booking-panel button,.booking-panel input,.booking-panel select{font:inherit;border:1px solid #b6cecc;border-radius:10px;padding:.65rem;color:inherit;background:#fff;min-height:44px;min-width:0;box-sizing:border-box}.booking-panel button:disabled{opacity:.5}.booking-panel button[type=submit]{background:#1bc5bd;color:#16263b;border-color:#1bc5bd;font-weight:700}.booking-panel label{display:grid;gap:.4rem;font-weight:500;min-width:0}.booking-panel select{width:100%}.time-row{display:flex;flex-wrap:wrap;gap:.65rem}.time-row>*{flex:1;min-width:0}.filters{display:flex;flex-wrap:wrap;gap:6px}.filters button[aria-pressed=true]{background:#1c263e;color:#fff}.booking-panel p{margin:0;line-height:1.75}.booking-panel p[role=alert]{color:#b43e30}.booking-panel .hint{font-size:.875rem;background:#f0f8f7;border-radius:10px;padding:.6rem .8rem;color:#3d5d63}.booking-panel .status-caption{font-size:.9rem;color:#556879}.booking-panel .watch-switch{justify-self:start}.booking-panel .schedule-caption{font-size:.9rem;color:#556879}
.booking-panel{color:#27262c;gap:12px}
.booking-panel h2{font-size:16px}.booking-panel h3{font-size:15px}
.booking-panel>p{font-size:13px;color:#85858a}
.booking-panel form,.booking-panel article{border-color:transparent;border-radius:16px;background:#f8f8f8;padding:14px}
.booking-panel button,.booking-panel input,.booking-panel select{border-radius:16px;border-color:#ddd}
.booking-panel button[type=submit]{background:#0caeb0;border-color:#0caeb0;color:#fff}
.booking-panel .filters{display:flex;gap:0;flex-wrap:nowrap;overflow-x:auto;border-bottom:1px solid #ececec}
.booking-panel .filters button{flex:1 0 auto;background:transparent;border:0;border-bottom:3px solid transparent;border-radius:0;color:#888;padding:10px 12px;font-size:12px}
.booking-panel .filters button[aria-pressed=true]{border-bottom-color:#ff6b5a;background:transparent;color:#e85e50;font-weight:650}
.booking-panel article strong{font-size:14px;color:#27262c}.booking-panel article p{font-size:12px;color:#818186}
.booking-panel article .booking-status{justify-self:start;padding:4px 9px;border-radius:6px;background:#e5f5f4;color:#087e80}
.booking-panel article .booking-status[data-state=cancelled],.booking-panel article .booking-status[data-state=rejected]{background:#fff0ee;color:#a52b2b}

.booking-panel .booking-add{display:grid;place-items:center;min-height:44px;background:white;border:1px solid #0caeb0;border-radius:16px;text-decoration:none;color:#087e80;font-size:13px;font-weight:650}
.booking-panel .date-heading{display:grid;gap:4px;font-size:14px}
.booking-panel .date-heading small{font-size:12px;color:#777;font-weight:400}
.booking-panel .quick-dates{display:flex;gap:8px;overflow-x:auto;padding-block:4px;scrollbar-width:thin}
.booking-panel .quick-dates button{flex:none;padding:8px;border:0;border-radius:9px;background:#eee;color:#27262c;font-size:12px;font-weight:600}
.booking-panel .quick-dates button[aria-pressed=true]{background:#1c263e;color:#fff}
.booking-panel .hour-tiles{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px}
.booking-panel .hour-tiles button{display:grid;place-items:center;gap:5px;border:0;border-radius:10px;background:#eee;padding:8px 3px;min-height:60px;font-size:13px;color:#27262c}
.booking-panel .hour-tiles button small{color:#777;font-size:11px}
.booking-panel .hour-tiles button[aria-pressed=true]{background:#1c263e;color:#fff}
.booking-panel .hour-tiles button[aria-pressed=true] small{color:#e1e4eb}
.booking-panel .hour-tiles button:disabled{opacity:1;background:#edf0f3;color:#76808d;border:1px dashed #c3cbd3;cursor:not-allowed}.booking-panel .hour-tiles button:disabled small{color:#89929b}.booking-panel .hour-tiles button:not(:disabled){background:#e5f5f4}.booking-panel .hour-tiles button:not(:disabled)[aria-pressed=true]{background:#1c263e;color:white}.booking-panel .hour-tiles button .slot-note{font-size:10px}
.booking-panel .booking-record{padding:10px 12px}
.booking-record-row{display:flex;align-items:center;gap:12px;min-width:0}
.booking-avatar{display:grid;place-items:center;inline-size:52px;block-size:52px;flex:none;border-radius:50%;background:#e8e8e8}
.booking-avatar svg{width:34px;height:34px;fill:#fff}
.booking-record-copy{min-width:0;flex:1;overflow-wrap:anywhere;line-height:1.55}
.booking-tags{display:flex;gap:5px;flex-wrap:wrap;margin-block-start:5px}
.booking-tags span{background:#e5f5f4;color:#334247;border-radius:5px;padding:4px 7px;font-size:11px}
.booking-record .booking-actions{display:flex;flex-wrap:wrap;gap:6px;align-items:center}
.booking-record .booking-actions button{flex:1;min-width:0;font-size:12px;padding:7px;background:white}
.booking-record .booking-actions p{flex-basis:100%}
`]})
export class BookingPanel implements OnInit {
 readonly role=input.required<'customer'|'provider'>();
 readonly initialBusinessId=input<string|null>(null);
 readonly view=input<'booking'|'appointments'>('booking');
 readonly quickDates=[{offset:0,label:'امروز'},{offset:7,label:'۱ هفته بعد'},{offset:30,label:'۳۰ روز بعد'},{offset:45,label:'۴۵ روز بعد'},{offset:60,label:'۶۰ روز بعد'}];
 quickDate(offset:number){const d=parseDay(this.today)!;d.setDate(d.getDate()+offset);return isoDay(d);}
 selectQuickDate(offset:number){this.day.setValue(this.quickDate(offset));this.day.markAsDirty();}
 hourTiles(){return this.scheduleRanges(false);}
 private selectedDuration(){return this.options()?.services.find(s=>String(s.id)===this.service.value)?.durationMinutes??this.options()?.schedule.slotMinutes??60;}
 durationLabel(){const minutes=this.selectedDuration();return minutes>=60&&minutes%60===0?persianDigits(String(minutes/60))+' ساعت':persianDigits(String(minutes))+' دقیقه';}
 slotEnabled(slot:TimeRange){const now=tehranClock(new Date());return !this.busy()&&(this.day.value>now.date||this.day.value===now.date&&timeMinutes(slot.start)>now.minute)&&(this.watchMode()||this.availabilityState()==='ready'&&!overlapsOwnBooking(this.day.value,slot,this.bookings(),this.editing())&&this.availability().some(r=>r.start===slot.start&&r.end===slot.end));}
 chooseSlot(slot:TimeRange){if(!this.slotEnabled(slot))return;this.start.setValue(slot.start,{emitEvent:false});this.end.setValue(slot.end,{emitEvent:false});}
 private readonly api=inject(WorkspaceApi);private readonly operations=inject(OperationsApi);readonly local=signal(true);readonly capacity=new FormControl(1,{nonNullable:true});
 readonly businesses=signal<{id:BookingId;name:string;bookingCapacity?:number}[]>([]);readonly businessId=signal<BookingId|null>(null);
 readonly bookings=signal<Booking[]>([]);readonly watches=signal<CapacityWatch[]>([]);readonly options=signal<Options|null>(null);
 readonly busy=signal(false);readonly error=signal('');readonly notice=signal('');
 readonly editing=signal<BookingId|null>(null);readonly filter=signal('all');readonly confirming=signal<BookingId|null>(null);
 readonly day=new FormControl('',{nonNullable:true});readonly start=new FormControl('',{nonNullable:true});readonly end=new FormControl('',{nonNullable:true});
 readonly service=new FormControl('',{nonNullable:true});get today(){return tehranClock(new Date()).date;}
 readonly availability=signal<TimeRange[]>([]);readonly availabilityState=signal<'idle'|'loading'|'ready'|'error'>('idle');
 readonly watchMode=signal(false);private availabilityRequest=0;
 private readonly destroyRef=inject(DestroyRef);
 private readonly realtime=inject(BookingRealtime);
 private readonly realtimePending=signal(false);
 private destroyed=false;
 private async refreshRealtime(){
   if(this.destroyed||this.busy()||!this.realtimePending())return;
   this.realtimePending.set(false);this.busy.set(true);
   const capacityDraft=this.capacity.dirty&&this.role()==='provider'?this.capacity.value:null;
   const business=this.businessId();
   try{await this.refresh();if(capacityDraft!==null&&this.businessId()===business)this.capacity.setValue(capacityDraft);}
   catch(e){if(!this.destroyed)this.error.set(this.errorText(e));}
   finally{this.busy.set(false);}
 }
 readonly timeLabel=persianTime;
 constructor(){
   // While a mutation or a manual load is in flight, coalesce invalidations.
   effect(()=>{if(this.realtimePending()&&!this.busy())queueMicrotask(()=>void this.refreshRealtime());});
   this.day.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(()=>{this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});void this.refreshAvailability();});
   this.service.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(()=>{this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});void this.refreshAvailability();});

 }
 readonly statusLabels:Record<string,string>={pending:'در انتظار تأیید',accepted:'تأیید شده',rejected:'رد شده',cancelled:'لغو شده'};
 readonly filters=['all','pending','accepted','rejected','cancelled'];
 readonly visible=computed(()=>this.bookings().filter(b=>(this.businessId()===null||b.businessId===this.businessId())&&(this.filter()==='all'||b.status===this.filter())));
 ngOnInit(){
   void this.load();
   const unsubscribe=this.realtime.subscribe(this.role(),()=>this.realtimePending.set(true));
   this.destroyRef.onDestroy(()=>{this.destroyed=true;unsubscribe();});
 }
 format(d:string){const date=parseDay(d);return date?jalaliFormat.format(date):'—';}
 active(b:Booking){return b.status==='pending'||b.status==='accepted';}
 private errorText(e:unknown){return e instanceof HttpErrorResponse&&e.status===409?'زمان انتخابی در دسترس نیست یا وضعیت درخواست تغییر کرده است.':'ارتباط یا ذخیره ناموفق بود. دوباره تلاش کنید.';}
 async load(){if(this.busy())return;this.busy.set(true);this.error.set('');try{
   const status=await this.api.status();this.local.set(status.workspace===true);
   const businesses=this.local()?(this.role()==='customer'?(await this.api.get<{businesses:NamedRow[]}>('/customer/businesses')).businesses:await this.api.get<NamedRow[]>('/businesses')):await this.operations.list<OperationBusiness>('/'+this.role()+'/businesses');
   this.businesses.set(businesses);const selected=this.businessId()??(this.local()?(Number(this.initialBusinessId())||null):this.initialBusinessId());const preferred=selected??(this.local()&&this.role()==='provider'?this.api.selectedBusinessId:null);
   this.businessId.set(businesses.some(b=>b.id===preferred)?preferred:businesses.length===1?businesses[0].id:null);
   await this.refresh();
 }catch(e){this.error.set(this.errorText(e));}finally{this.busy.set(false);}}
 private async refresh(){
   const id=this.businessId();
   if(this.local()){
     if(this.role()==='provider')this.bookings.set(id===null?[]:await this.api.get<Booking[]>(`/businesses/${id}/bookings`));
     else{this.bookings.set(await this.api.get<Booking[]>('/customer/bookings'));this.options.set(id===null?null:await this.api.get<Options>(`/customer/businesses/${id}/booking-options`));await this.refreshAvailability();}
     return;
   }
   const selected=this.businesses().filter(b=>this.role()==='customer'?(id===null||b.id===id):b.id===id);
   this.bookings.set((await Promise.all(selected.map(async b=>
     (await this.operations.list<OperationBooking>('/'+this.role()+'/businesses/'+encodeURIComponent(String(b.id))+'/bookings')).map(v=>({id:v.id,businessId:b.id,businessName:b.name,serviceId:v.businessServiceId,service:v.serviceName,date:v.date,start:v.start.slice(0,5),end:v.end.slice(0,5),status:v.status,customerName:v.customerName??''}))))).flat());
   if(this.role()==='provider'){this.capacity.setValue(this.businesses().find(b=>b.id===id)?.bookingCapacity??1);return;}
   if(id===null){this.options.set(null);this.watches.set([]);return;}
   const opt=await this.operations.get<{services:{id:string;name:string;durationMinutes?:number|null}[];workIntervals:{weekday:number;ordinal:number;start:string;end:string}[];holidays:string[];isMuted:boolean;slotMinutes:number}>('/customer/businesses/'+encodeURIComponent(String(id))+'/booking-options');
   const days=Array.from({length:7},(_,i)=>{const a=opt.workIntervals.filter(w=>w.weekday===i).sort((a,b)=>a.ordinal-b.ordinal);return {enabled:a.length>0,start:a[0]?.start.slice(0,5)??'',end:a[0]?.end.slice(0,5)??'',second:a.length>1,start2:a[1]?.start.slice(0,5)??'',end2:a[1]?.end.slice(0,5)??''};});
   this.options.set({isMuted:opt.isMuted,services:opt.services,schedule:{days,holidays:opt.holidays,slotMinutes:opt.slotMinutes}});
   await this.refreshAvailability();
   this.watches.set(await this.operations.get<CapacityWatch[]>('/customer/businesses/'+encodeURIComponent(String(id))+'/capacity-watches'));
 }
 async select(value:string){if(this.busy())return;this.businessId.set(value?(this.local()?Number(value):value):null);this.reset();this.options.set(null);this.error.set('');this.notice.set('');this.busy.set(true);try{await this.refresh();}catch(e){this.error.set(this.errorText(e));}finally{this.busy.set(false);}}
 private scheduleRanges(futureOnly=true):TimeRange[]{
   const date=parseDay(this.day.value),opts=this.options();if(!date||!opts||opts.schedule.holidays.includes(this.day.value))return [];
   const d=opts.schedule.days[(date.getDay()+1)%7];if(!d?.enabled)return [];
   if(!this.service.value)return [];
   const now=tehranClock(new Date());if(this.day.value<now.date)return [];
   const min=this.day.value===now.date?now.minute+1:0;
   const slots=bookingCandidates([{start:d.start,end:d.end},...(d.second?[{start:d.start2,end:d.end2}]:[])],opts.schedule.slotMinutes??60,this.selectedDuration());
   return futureOnly?slots.filter(slot=>timeMinutes(slot.start)>=min):slots;
 }
 hoursLabel(){const date=parseDay(this.day.value),opts=this.options();if(!date||!opts)return 'ابتدا تاریخ انتخاب کنید.';if(opts.schedule.holidays.includes(this.day.value))return 'روز تعطیل است.';const d=opts.schedule.days[(date.getDay()+1)%7];return !d?.enabled?'روز غیرکاری':'ساعات کاری: '+persianTime(d.start)+' تا '+persianTime(d.end)+(d.second?'، '+persianTime(d.start2)+' تا '+persianTime(d.end2):'');}
 selectableRanges(){return this.watchMode()?this.scheduleRanges():this.availability();}
 private selectedSlot(ranges:TimeRange[]){return ranges.some(r=>r.start===this.start.value&&r.end===this.end.value);}
 private defaultTimes(){
   if(!this.watchMode()&&this.availabilityState()!=='ready')return;
   if(!this.selectedSlot(this.selectableRanges())){
      this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});
   }
 }
 async refreshAvailability(){
   const request=++this.availabilityRequest,id=this.businessId(),date=this.day.value,edit=this.editing();
   this.availability.set([]);this.availabilityState.set('idle');
   if(this.role()!=='customer'||id===null||!parseDay(date)||!this.options()||!this.service.value)return;
   this.availabilityState.set('loading');
   const query=new URLSearchParams({date,slots:"true",serviceId:this.service.value});if(edit!==null)query.set('exclude',String(edit));
   const path='/customer/businesses/'+encodeURIComponent(String(id))+'/booking-availability?'+query.toString();
   try{
     const rows=await (this.local()?this.api:this.operations).get<TimeRange[]>(path);
     if(request!==this.availabilityRequest)return;
     this.availability.set(rows);this.availabilityState.set('ready');this.defaultTimes();
   }catch{
     if(request!==this.availabilityRequest)return;
     this.availabilityState.set('error');
     if(!this.watchMode()){this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});}
   }
 }
 toggleWatchMode(){this.watchMode.update(v=>!v);this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});this.defaultTimes();}
 canSubmit(){return !this.busy()&&!this.watchMode()&&this.availabilityState()==='ready'&&(this.editing()!==null||!!this.service.value)&&!!this.day.value&&this.slotEnabled({start:this.start.value,end:this.end.value})&&this.selectedSlot(this.scheduleRanges());}
 canWatch(){return this.watchMode()&&!this.busy()&&!this.options()?.isMuted&&!!this.day.value&&!!this.service.value&&this.selectedSlot(this.scheduleRanges());}
 edit(b:Booking){if(!this.active(b)||this.busy())return;this.watchMode.set(false);this.editing.set(b.id);this.day.setValue(b.date,{emitEvent:false});this.start.setValue(b.start,{emitEvent:false});this.end.setValue(b.end,{emitEvent:false});this.service.setValue(String(b.serviceId),{emitEvent:false});void this.refreshAvailability();}
 reset(){++this.availabilityRequest;this.editing.set(null);this.watchMode.set(false);this.day.setValue('',{emitEvent:false});this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});this.service.setValue('',{emitEvent:false});this.confirming.set(null);this.availability.set([]);this.availabilityState.set('idle');}
 async submit(){const id=this.businessId(),edit=this.editing(),date=this.day.value,start=this.start.value,end=this.end.value,serviceId=this.local()?Number(this.service.value):this.service.value;if(id===null||!this.canSubmit())return;
   const base=this.local()?'/customer/bookings':'/customer/businesses/'+encodeURIComponent(String(id))+'/bookings';
   await this.mutate(edit===null?base:base+'/'+edit+'/reschedule',edit===null?{businessId:id,serviceId,date,start,end}:{date,start,end},'درخواست نوبت ثبت شد؛ تأیید خدمات‌دهنده لازم است.',edit===null);}
 async status(b:Booking,status:string){if(this.role()==='customer'){if(status==='cancelled')await this.mutate(this.local()?`/customer/bookings/${b.id}/cancel`:`/customer/businesses/${b.businessId}/bookings/${b.id}/cancel`,{},'نوبت لغو شد.');}else await this.mutate(this.local()?`/businesses/${b.businessId}/bookings/${b.id}/status`:`/provider/businesses/${b.businessId}/bookings/${b.id}/status`,{status},'وضعیت نوبت ذخیره شد.');}
 async watch(){
    const id=this.businessId(),date=this.day.value,start=this.start.value,end=this.end.value,serviceId=this.service.value;
    if(this.local()||this.role()!=='customer'||id===null||!this.canWatch())return;
    await this.mutate('/customer/businesses/'+id+'/capacity-watches',{serviceId,date,start,end},'در صورت باز شدن این ظرفیت یک اعلان داخلی دریافت می‌کنید. نوبتی رزرو نشده است.');
  }
  async stopWatch(w:CapacityWatch){if(this.local()||!this.businessId()||!w.isActive)return;await this.mutate('/customer/businesses/'+this.businessId()+'/capacity-watches/'+w.id+'/stop',{},'اطلاع‌رسانی متوقف شد.');}
 async saveCapacity(){const id=this.businessId(),capacity=this.capacity.value;if(this.local()||id===null||!Number.isInteger(capacity)||capacity<1||capacity>100)return;
   if(await this.mutate('/provider/businesses/'+id+'/booking-capacity',{capacity},'ظرفیت نوبت ذخیره شد.'))await this.load();
 }
 private async mutate(path:string,body:object,notice:string,keepBookingFilters=false){if(this.busy())return false;this.busy.set(true);this.error.set('');this.notice.set('');try{if(this.local())await this.api.post(path,body);else await this.operations.post(path,body);// After a new booking, keep the same service/date in the form. Reload
   // availability after the committed write so the occupied tile remains visible.
   if(keepBookingFilters){this.start.setValue('',{emitEvent:false});this.end.setValue('',{emitEvent:false});}
   await this.refresh();if(!keepBookingFilters)this.reset();this.notice.set(notice);return true;}catch(e){this.error.set(this.errorText(e));if(e instanceof HttpErrorResponse&&e.status===409&&this.role()==='customer')await this.refreshAvailability();return false;}finally{this.busy.set(false);}}
}
