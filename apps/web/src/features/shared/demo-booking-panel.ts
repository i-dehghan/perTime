import { Component,computed,inject,input,signal,OnInit } from '@angular/core';
import { FormControl,ReactiveFormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { DemoCatalogApi,NamedRow,ServiceRow } from '../live/demo-catalog-api';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { isoDay,parseDay,jalaliFormat } from '../design-preview/jalali-date';
interface Booking {id:number;businessId:number;businessName:string;serviceId:number;service:string;date:string;start:string;end:string;status:string;customerName:string}
interface WorkDay {enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}
interface Options {services:ServiceRow[];schedule:{days:WorkDay[];holidays:string[]}}
@Component({selector:'pertime-demo-booking-panel',imports:[ReactiveFormsModule,JalaliPicker],templateUrl:'./demo-booking-panel.html',styles:[`:host{display:block}.booking-panel{display:grid;gap:.75rem}.booking-panel article{border:1px solid #d5e0e0;border-radius:12px;padding:.7rem;display:grid;gap:.5rem}.booking-panel button,.booking-panel input,.booking-panel select{font:inherit;border:1px solid #9bb9b8;border-radius:8px;padding:.55rem;color:inherit;background:transparent}.booking-panel button:disabled{opacity:.5}.booking-panel label{display:grid;gap:.3rem}.time-row{display:flex;flex-wrap:wrap;gap:.5rem}.time-row>*{flex:1;min-width:0}.booking-panel p{margin:0}.booking-panel p[role=alert]{color:#b43e30}`]})
export class DemoBookingPanel implements OnInit {
 readonly role=input.required<'customer'|'provider'>();
 readonly initialBusinessId=input<string|null>(null);
 private readonly api=inject(DemoCatalogApi);
 readonly businesses=signal<NamedRow[]>([]);readonly businessId=signal<number|null>(null);
 readonly bookings=signal<Booking[]>([]);readonly options=signal<Options|null>(null);
 readonly busy=signal(false);readonly error=signal('');readonly notice=signal('');
 readonly editing=signal<number|null>(null);readonly filter=signal('all');readonly confirming=signal<number|null>(null);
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
   const businesses=this.role()==='customer'?(await this.api.get<{businesses:NamedRow[]}>('/customer/businesses')).businesses:await this.api.get<NamedRow[]>('/businesses');
   this.businesses.set(businesses);const selected=this.businessId()??(Number(this.initialBusinessId())||null);const preferred=selected??(this.role()==='provider'?this.api.selectedBusinessId:null);
   this.businessId.set(businesses.some(b=>b.id===preferred)?preferred:businesses.length===1?businesses[0].id:null);
   await this.refresh();
 }catch(e){this.error.set(this.errorText(e));}finally{this.busy.set(false);}}
 private async refresh(){const id=this.businessId();if(this.role()==='provider'){this.bookings.set(id===null?[]:await this.api.get<Booking[]>(`/businesses/${id}/bookings`));}else{this.bookings.set(await this.api.get<Booking[]>('/customer/bookings'));this.options.set(id===null?null:await this.api.get<Options>(`/customer/businesses/${id}/booking-options`));}}
 async select(value:string){if(this.busy())return;this.businessId.set(value?Number(value):null);this.reset();this.options.set(null);this.error.set('');this.notice.set('');this.busy.set(true);try{await this.refresh();}catch(e){this.error.set(this.errorText(e));}finally{this.busy.set(false);}}
 hoursLabel(){const date=parseDay(this.day.value),opts=this.options();if(!date||!opts)return 'ابتدا تاریخ انتخاب کنید.';if(opts.schedule.holidays.includes(this.day.value))return 'روز تعطیل است.';const d=opts.schedule.days[(date.getDay()+1)%7];return !d?.enabled?'روز غیرکاری':d.start+' تا '+d.end+(d.second?'، '+d.start2+' تا '+d.end2:'');}
 edit(b:Booking){if(!this.active(b)||this.busy())return;this.editing.set(b.id);this.day.setValue(b.date);this.start.setValue(b.start);this.end.setValue(b.end);this.service.setValue(String(b.serviceId));}
 reset(){this.editing.set(null);this.day.setValue('');this.start.setValue('');this.end.setValue('');this.service.setValue('');this.confirming.set(null);}
 async submit(){const id=this.businessId(),edit=this.editing(),date=this.day.value,start=this.start.value,end=this.end.value,serviceId=Number(this.service.value);if(id===null||!date||!start||!end||start>=end||(!edit&&!serviceId)||this.busy())return;
   await this.mutate(edit===null?'/customer/bookings':`/customer/bookings/${edit}/reschedule`,edit===null?{businessId:id,serviceId,date,start,end}:{date,start,end},'درخواست نوبت ثبت شد؛ تأیید خدمات‌دهنده لازم است.');}
 async status(b:Booking,status:string){if(this.role()==='customer'){if(status==='cancelled')await this.mutate(`/customer/bookings/${b.id}/cancel`,{},'نوبت لغو شد.');}else await this.mutate(`/businesses/${b.businessId}/bookings/${b.id}/status`,{status},'وضعیت نوبت ذخیره شد.');}
 private async mutate(path:string,body:object,notice:string){if(this.busy())return;this.busy.set(true);this.error.set('');this.notice.set('');try{await this.api.post(path,body);await this.refresh();this.reset();this.notice.set(notice);}catch(e){this.error.set(this.errorText(e));}finally{this.busy.set(false);}}
}
