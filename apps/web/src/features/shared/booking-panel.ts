import { Component,computed,inject,input,signal,OnInit } from '@angular/core';
import { FormControl,ReactiveFormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { OperationsApi, OperationBusiness, OperationBooking } from '../live/operations-api';
import { WorkspaceApi,NamedRow,ServiceRow } from '../live/workspace-api';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { isoDay,parseDay,jalaliFormat } from '../design-preview/jalali-date';
type BookingId=number|string;
interface Booking {id:BookingId;businessId:BookingId;businessName:string;serviceId:BookingId;service:string;date:string;start:string;end:string;status:string;customerName:string}
interface CapacityWatch {id:string;businessServiceId:string;serviceName:string;date:string;start:string;end:string;isActive:boolean;fulfilledUtc:string|null}
interface WorkDay {enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}
interface Options {isMuted?:boolean;services:{id:BookingId;name:string}[];schedule:{days:WorkDay[];holidays:string[]}}
@Component({selector:'pertime-booking-panel',imports:[ReactiveFormsModule,JalaliPicker],templateUrl:'./booking-panel.html',styles:[`:host{display:block}.booking-panel{display:grid;gap:.75rem}.booking-panel article{border:1px solid #d5e0e0;border-radius:12px;padding:.7rem;display:grid;gap:.5rem}.booking-panel button,.booking-panel input,.booking-panel select{font:inherit;border:1px solid #9bb9b8;border-radius:8px;padding:.55rem;color:inherit;background:transparent}.booking-panel button:disabled{opacity:.5}.booking-panel label{display:grid;gap:.3rem}.time-row{display:flex;flex-wrap:wrap;gap:.5rem}.time-row>*{flex:1;min-width:0}.booking-panel p{margin:0}.booking-panel p[role=alert]{color:#b43e30}`]})
export class BookingPanel implements OnInit {
 readonly role=input.required<'customer'|'provider'>();
 readonly initialBusinessId=input<string|null>(null);
 private readonly api=inject(WorkspaceApi);private readonly operations=inject(OperationsApi);readonly local=signal(true);readonly capacity=new FormControl(1,{nonNullable:true});
 readonly businesses=signal<{id:BookingId;name:string;bookingCapacity?:number}[]>([]);readonly businessId=signal<BookingId|null>(null);
 readonly bookings=signal<Booking[]>([]);readonly watches=signal<CapacityWatch[]>([]);readonly options=signal<Options|null>(null);
 readonly busy=signal(false);readonly error=signal('');readonly notice=signal('');
 readonly editing=signal<BookingId|null>(null);readonly filter=signal('all');readonly confirming=signal<BookingId|null>(null);
 readonly day=new FormControl('',{nonNullable:true});readonly start=new FormControl('',{nonNullable:true});readonly end=new FormControl('',{nonNullable:true});
 readonly service=new FormControl('',{nonNullable:true});readonly today=isoDay(new Date());
 readonly statusLabels:Record<string,string>={pending:'در انتظار تأیید',accepted:'تأیید شده',rejected:'رد شده',cancelled:'لغو شده'};
 readonly filters=['all','pending','accepted','rejected','cancelled'];
 readonly visible=computed(()=>this.bookings().filter(b=>(this.businessId()===null||b.businessId===this.businessId())&&(this.filter()==='all'||b.status===this.filter())));
 ngOnInit(){void this.load();}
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
     else{this.bookings.set(await this.api.get<Booking[]>('/customer/bookings'));this.options.set(id===null?null:await this.api.get<Options>(`/customer/businesses/${id}/booking-options`));}
     return;
   }
   const selected=this.businesses().filter(b=>this.role()==='customer'?(id===null||b.id===id):b.id===id);
   this.bookings.set((await Promise.all(selected.map(async b=>
     (await this.operations.list<OperationBooking>('/'+this.role()+'/businesses/'+encodeURIComponent(String(b.id))+'/bookings')).map(v=>({id:v.id,businessId:b.id,businessName:b.name,serviceId:v.businessServiceId,service:v.serviceName,date:v.date,start:v.start.slice(0,5),end:v.end.slice(0,5),status:v.status,customerName:v.customerName??''}))))).flat());
   if(this.role()==='provider'){this.capacity.setValue(this.businesses().find(b=>b.id===id)?.bookingCapacity??1);return;}
   if(id===null){this.options.set(null);this.watches.set([]);return;}
   const opt=await this.operations.get<{services:{id:string;name:string}[];workIntervals:{weekday:number;ordinal:number;start:string;end:string}[];holidays:string[];isMuted:boolean}>('/customer/businesses/'+encodeURIComponent(String(id))+'/booking-options');
   const days=Array.from({length:7},(_,i)=>{const a=opt.workIntervals.filter(w=>w.weekday===i).sort((a,b)=>a.ordinal-b.ordinal);return {enabled:a.length>0,start:a[0]?.start.slice(0,5)??'',end:a[0]?.end.slice(0,5)??'',second:a.length>1,start2:a[1]?.start.slice(0,5)??'',end2:a[1]?.end.slice(0,5)??''};});
   this.options.set({isMuted:opt.isMuted,services:opt.services,schedule:{days,holidays:opt.holidays}});
   this.watches.set(await this.operations.get<CapacityWatch[]>('/customer/businesses/'+encodeURIComponent(String(id))+'/capacity-watches'));
 }
 async select(value:string){if(this.busy())return;this.businessId.set(value?(this.local()?Number(value):value):null);this.reset();this.options.set(null);this.error.set('');this.notice.set('');this.busy.set(true);try{await this.refresh();}catch(e){this.error.set(this.errorText(e));}finally{this.busy.set(false);}}
 hoursLabel(){const date=parseDay(this.day.value),opts=this.options();if(!date||!opts)return 'ابتدا تاریخ انتخاب کنید.';if(opts.schedule.holidays.includes(this.day.value))return 'روز تعطیل است.';const d=opts.schedule.days[(date.getDay()+1)%7];return !d?.enabled?'روز غیرکاری':d.start+' تا '+d.end+(d.second?'، '+d.start2+' تا '+d.end2:'');}
 edit(b:Booking){if(!this.active(b)||this.busy())return;this.editing.set(b.id);this.day.setValue(b.date);this.start.setValue(b.start);this.end.setValue(b.end);this.service.setValue(String(b.serviceId));}
 reset(){this.editing.set(null);this.day.setValue('');this.start.setValue('');this.end.setValue('');this.service.setValue('');this.confirming.set(null);}
 async submit(){const id=this.businessId(),edit=this.editing(),date=this.day.value,start=this.start.value,end=this.end.value,serviceId=this.local()?Number(this.service.value):this.service.value;if(id===null||!date||!start||!end||start>=end||(!edit&&!serviceId)||this.busy())return;
   const base=this.local()?'/customer/bookings':'/customer/businesses/'+encodeURIComponent(String(id))+'/bookings';
   await this.mutate(edit===null?base:base+'/'+edit+'/reschedule',edit===null?{businessId:id,serviceId,date,start,end}:{date,start,end},'درخواست نوبت ثبت شد؛ تأیید خدمات‌دهنده لازم است.');}
 async status(b:Booking,status:string){if(this.role()==='customer'){if(status==='cancelled')await this.mutate(this.local()?`/customer/bookings/${b.id}/cancel`:`/customer/businesses/${b.businessId}/bookings/${b.id}/cancel`,{},'نوبت لغو شد.');}else await this.mutate(this.local()?`/businesses/${b.businessId}/bookings/${b.id}/status`:`/provider/businesses/${b.businessId}/bookings/${b.id}/status`,{status},'وضعیت نوبت ذخیره شد.');}
 async watch(){
    const id=this.businessId(),date=this.day.value,start=this.start.value,end=this.end.value,serviceId=this.service.value;
    if(this.local()||this.role()!=='customer'||this.options()?.isMuted||id===null||!date||!start||!end||start>=end||!serviceId||this.busy())return;
    await this.mutate('/customer/businesses/'+id+'/capacity-watches',{serviceId,date,start,end},'در صورت باز شدن این ظرفیت یک اعلان داخلی دریافت می‌کنید. نوبتی رزرو نشده است.');
  }
  async stopWatch(w:CapacityWatch){if(this.local()||!this.businessId()||!w.isActive)return;await this.mutate('/customer/businesses/'+this.businessId()+'/capacity-watches/'+w.id+'/stop',{},'اطلاع‌رسانی متوقف شد.');}
 async saveCapacity(){const id=this.businessId(),capacity=this.capacity.value;if(this.local()||id===null||!Number.isInteger(capacity)||capacity<1||capacity>100)return;
   if(await this.mutate('/provider/businesses/'+id+'/booking-capacity',{capacity},'ظرفیت نوبت ذخیره شد.'))await this.load();
 }
 private async mutate(path:string,body:object,notice:string){if(this.busy())return false;this.busy.set(true);this.error.set('');this.notice.set('');try{if(this.local())await this.api.post(path,body);else await this.operations.post(path,body);await this.refresh();this.reset();this.notice.set(notice);return true;}catch(e){this.error.set(this.errorText(e));return false;}finally{this.busy.set(false);}}
}
