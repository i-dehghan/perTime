import { OperationsApi, OperationBusiness } from '../live/operations-api';
import { WorkspaceApi, NamedRow, ServiceRow } from '../live/workspace-api';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { PersianTimePicker } from './persian-time-picker';
import { persianTime } from './persian-time-model';
import { jalaliFormat,parseDay } from '../design-preview/jalali-date';
import { NgTemplateOutlet } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf } from '../shared/preview-catalog-model';
import { customer, provider } from '../design-preview/preview-screens';
import { workHours, businessDraft, businessCategory, businessServices, customerDraft, businessLocationDraft } from '../design-preview/preview-state';
import { validWorkHours } from '../design-preview/preview-interactions';
import { IranMap } from './iran-map';
import type { GeoPoint } from './iran-map-model';

@Component({selector:'pertime-preview-setup',imports:[RouterLink,ReactiveFormsModule,IranMap,JalaliPicker,PersianTimePicker,NgTemplateOutlet],templateUrl:'./preview-setup.html'})
export class PreviewSetup {
  private readonly api=inject(WorkspaceApi);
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
  readonly query=signal('');
  readonly fields=(this.screen?.fields??[]).map(label=>({label,control:new FormControl((this.role==='provider' ? businessDraft() : customerDraft())[label]??'',{nonNullable:true})}));
  readonly notice=signal('');
  readonly hasLocationFields=this.role==='provider'&&(this.key==='setup'||this.key==='edit');
  readonly selectedLocation=signal<GeoPoint | null>(this.hasLocationFields?businessLocationDraft():null);
  readonly categories=computed(()=>categoriesOf(previewData()));
  readonly selected=signal(businessCategory());
  readonly selectedCategory=computed(()=>this.categories().find(row=>String(row.id)===this.selected()));
  chooseCategory(value:string){if(this.role!=='provider'||!this.categories().some(row=>String(row.id)===value))return;this.selected.set(value);if(businessCategory()!==value){businessCategory.set(value);businessServices.set([]);}}
  readonly setupError=signal('');
  saveSetup(){if(this.fields.some(f=>!f.control.value.trim())){this.setupError.set('تمام اطلاعات را وارد کنید.');return;}this.setupError.set('');const target=this.role==='provider'?businessDraft:customerDraft;target.set(Object.fromEntries(this.fields.map(f=>[f.label,f.control.value.trim()])));if(this.hasLocationFields)businessLocationDraft.set(this.selectedLocation());this.save();}
  readonly mode=signal<'loading'|'preview'|'demo'|'error'>('loading');
  readonly busy=signal(false);
  readonly error=signal('');
  readonly productionSchedule=signal(false);
  private readonly operations=inject(OperationsApi);
  readonly businesses=signal<{id:number|string;name:string}[]>([]);
  readonly businessId=signal<number|string|null>(null);
  readonly hasPhoto=signal(false);
  readonly photoVersion=signal(0);
  readonly photoNotice=signal('');
  readonly photoUrl=computed(()=>this.hasPhoto()&&this.businessId()!==null?(this.productionSchedule()?this.operations:this.api).businessPhotoUrl('provider',String(this.businessId()),this.photoVersion()):null);
  async uploadPhoto(input:HTMLInputElement){
    const file=input.files?.[0],id=this.businessId();input.value='';
    if(!file||this.busy()||id===null)return;
    this.error.set('');this.photoNotice.set('');
    if(!['image/jpeg','image/png'].includes(file.type)||file.size===0||file.size>4*1024*1024){this.error.set('تصویر باید JPEG یا PNG و حداکثر ۴ مگابایت باشد.');return;}
    this.busy.set(true);
    try{await (this.productionSchedule()?this.operations:this.api).uploadBusinessPhoto(String(id),file);this.hasPhoto.set(true);this.photoVersion.update(v=>v+1);this.photoNotice.set('تصویر کسب‌وکار ذخیره شد.');}
    catch{this.error.set('ثبت تصویر ناموفق بود. تصویر معتبر و حداکثر ۴۰۹۶ پیکسل در هر بعد انتخاب کنید.');}
    finally{this.busy.set(false);}
  }
  readonly serverCategories=signal<{id:number|string;name:string;parentId?:number|string|null;defaultIntervalDays?:number|null}[]>([]);
  readonly serverCategory=signal<number|string|null>(null);
  readonly serverServices=signal<{id:number|string;categoryId:number|string;name:string;intervalDays:number;isActive?:boolean}[]>([]);
  private creationRequest:string|null=null;
  readonly serviceName=new FormControl('',{nonNullable:true});
  readonly interval=new FormControl<number|null>(30);
  categoryLabel(c:{id:number|string;name:string;parentId?:number|string|null}){const parent=this.serverCategories().find(p=>p.id===c.parentId);return parent?parent.name+' / '+c.name:c.name;}
  private resetInterval(){this.interval.setValue(this.productionSchedule()?this.serverCategories().find(c=>c.id===this.serverCategory())?.defaultIntervalDays??null:30);}
  constructor(){void this.load();}
  async load(){
    if(this.role!=='provider'||!['setup','edit','category','services','schedule'].includes(this.key)){this.mode.set('preview');return;}
    this.mode.set('loading');this.error.set('');
    try{
      const status=await this.api.status();
      if(!status.workspace){

        this.productionSchedule.set(true);
        this.businesses.set(await this.operations.list<OperationBusiness>('/provider/businesses'));
        this.serverCategories.set(await this.operations.get<{id:string;name:string;parentId:string|null;defaultIntervalDays:number|null}[]>('/provider/categories'));
        this.mode.set('demo');
        const selected=this.operations.selectedBusinessId;
        if(selected&&this.businesses().some(b=>b.id===selected))await this.selectBusiness(selected);else if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);
        return;
      }
      this.productionSchedule.set(false);
      this.businesses.set(await this.api.get<NamedRow[]>('/businesses'));
      this.serverCategories.set(await this.api.get<NamedRow[]>('/categories'));
      this.mode.set('demo');
      const selected=this.api.selectedBusinessId;
      if(selected!==null&&this.businesses().some(b=>b.id===selected))await this.selectBusiness(selected);else if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);
    }catch(error){this.mode.set('error');this.error.set('دریافت اطلاعات ناموفق بود. ورود خدمات‌دهنده و اتصال سرور را بررسی کنید.');}
  }
  async selectBusiness(value:number|string|null){
    const id=value===null?null:this.productionSchedule()?String(value):Number(value);
    if(this.busy())return;
    this.businessId.set(id);this.hasPhoto.set(false);this.photoNotice.set('');this.serverCategory.set(null);this.serverServices.set([]);this.notice.set('');this.error.set('');
    for(const field of this.fields)field.control.setValue('');this.selectedLocation.set(null);
    this.holidays.set([]);this.scheduleReady.set(false);this.editingDay.set(null);
    if(this.key==='schedule')this.setDays(workHours().map(d=>({...d,enabled:false,second:false})));
    if(id===null)return;
    if(typeof id==='number')this.api.selectedBusinessId=id;else this.operations.selectedBusinessId=id;
    this.busy.set(true);
    try{
      if(this.key==='schedule'){const schedule=this.productionSchedule()?await this.operations.get<{days:ReturnType<typeof workHours>;holidays:string[]}>(`/provider/businesses/${id}/work-schedule`):await this.api.get<{days:ReturnType<typeof workHours>;holidays:string[]}>(`/businesses/${id}/work-schedule`);this.setDays(schedule.days);this.holidays.set(schedule.holidays);this.scheduleReady.set(true);return;}
      const path=`/businesses/${id}/profile`;
      type Profile={firstName:string;lastName:string;province:string;city:string;address:string;latitude:number|null;longitude:number|null;categoryId:number|string|null;hasPhoto?:boolean}|null;
      const profile=this.productionSchedule()?await this.operations.get<Profile>('/provider'+path):await this.api.get<Profile>(path);
      const values=[profile?.firstName,profile?.lastName,this.businesses().find(b=>b.id===id)?.name,profile?.province,profile?.city,profile?.address];
      this.fields.forEach((f,i)=>f.control.setValue(values[i]??''));
      if(profile?.latitude!=null&&profile.longitude!=null)this.selectedLocation.set({lat:profile.latitude,lng:profile.longitude});
      this.hasPhoto.set(profile?.hasPhoto===true);this.serverCategory.set(profile?.categoryId??null);this.resetInterval();
      this.serverServices.set(this.productionSchedule()?await this.operations.get<{id:string;categoryId:string;name:string;intervalDays:number;isActive:boolean}[]>(`/provider/businesses/${id}/service-catalog`):await this.api.get<(ServiceRow & {isActive?:boolean})[]>(`/businesses/${id}/service-catalog`));
    }catch{this.businessId.set(null);this.error.set('دریافت مشخصات کسب‌وکار ناموفق بود.');}finally{this.busy.set(false);}
  }
  async saveProfile(){
    if(this.busy()||this.mode()!=='demo')return;
    const [firstName,lastName,name,province,city,address]=this.fields.map(f=>f.control.value.trim());
    if(!firstName||!lastName||!name||!province||!city||!address){this.error.set('تمام اطلاعات را وارد کنید.');return;}
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{
      const point=this.selectedLocation();
      const body={id:this.businessId(),firstName,lastName,name,province,city,address,latitude:point?.lat??null,longitude:point?.lng??null};
      if(this.productionSchedule()){
        if(this.businessId()===null&&!this.creationRequest)this.creationRequest=crypto.randomUUID();
        const result=await this.operations.post<{id:string}>('/provider/businesses/profile',{...body,requestId:this.creationRequest});
        this.creationRequest=null;this.businessId.set(result.id);this.operations.selectedBusinessId=result.id;
        this.businesses.set(await this.operations.list<OperationBusiness>('/provider/businesses'));
      }else{
        const result=await this.api.post('/businesses/profile',body) as {id:number};
        this.businessId.set(result.id);this.api.selectedBusinessId=result.id;this.businesses.set(await this.api.get<NamedRow[]>('/businesses'));
      }
      this.notice.set('مشخصات کسب‌وکار در سرور ذخیره شد.');
    }catch{this.error.set('ذخیره اطلاعات ناموفق بود. پیش از تلاش مجدد فهرست را تازه کنید.');}finally{this.busy.set(false);}
  }
  async saveCategory(id:number|string){
    if(this.busy()||this.businessId()===null)return;
    this.busy.set(true);this.error.set('');
    try{if(this.productionSchedule())await this.operations.post(`/provider/businesses/${this.businessId()}/category`,{categoryId:id});else await this.api.post(`/businesses/${this.businessId()}/category`,{categoryId:id});this.serverCategory.set(id);this.resetInterval();}catch{this.error.set('ذخیره دسته‌بندی ناموفق بود. ابتدا مشخصات کسب‌وکار را ذخیره کنید.');}finally{this.busy.set(false);}
  }
  async addService(){
    const id=this.businessId(),categoryId=this.serverCategory(),name=this.serviceName.value.trim(),intervalDays=this.interval.value;
    if(this.busy()||id===null||categoryId===null)return;
    if(!name||name.length>120||intervalDays===null||!Number.isInteger(intervalDays)||intervalDays<1||intervalDays>3650){this.error.set('نام و تناوب معتبر وارد کنید.');return;}
    this.busy.set(true);this.error.set('');
    try{if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/services`,{name,categoryId,intervalDays});else await this.api.post(`/businesses/${id}/services`,{name,categoryId,intervalDays});this.serviceName.setValue('');this.resetInterval();this.serverServices.set(this.productionSchedule()?await this.operations.get<{id:string;categoryId:string;name:string;intervalDays:number;isActive:boolean}[]>(`/provider/businesses/${id}/service-catalog`):await this.api.get<(ServiceRow & {isActive?:boolean})[]>(`/businesses/${id}/service-catalog`));}catch{this.error.set('ثبت یا دریافت خدمات ناموفق بود.');}finally{this.busy.set(false);}
  }
  async setServiceActive(service:{id:number|string;isActive?:boolean}){
    const id=this.businessId();if(id===null||this.busy())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{const body={isActive:service.isActive===false};
    if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/services/${service.id}/active`,body);else await this.api.post(`/businesses/${id}/services/${service.id}/active`,body);
    this.serverServices.set(this.productionSchedule()?await this.operations.get<{id:string;categoryId:string;name:string;intervalDays:number;isActive:boolean}[]>(`/provider/businesses/${id}/service-catalog`):await this.api.get<(ServiceRow & {isActive?:boolean})[]>(`/businesses/${id}/service-catalog`));this.notice.set('وضعیت خدمت ذخیره شد؛ سوابق قبلی محفوظ است.');}
    catch{this.error.set('تغییر وضعیت خدمت ناموفق بود.');}finally{this.busy.set(false);}
  }
  readonly introStep=signal(0);
  nextIntro(){this.introStep.update(i=>Math.min(2,i+1));}
  readonly introTitles=['خدماتت رو ثبت کن، بقیه‌ش با پرتایم','نه مشتری فراموش می‌کنه، نه خدمات عقب می‌افته','همیشه سر وقت، نه فراموشی، نه تأخیر'];
  readonly selectedServices=businessServices;
  readonly availableServices=computed(()=>servicesOf(previewData(),businessCategory()));
  readonly validSelectedServices=computed(()=>this.availableServices().filter(row=>this.selectedServices().includes(String(row.id))));
  toggleService(id:string){if(!this.availableServices().some(row=>String(row.id)===id))return;this.selectedServices.update(items=>items.includes(id)?items.filter(item=>item!==id):[...items,id]);}
  readonly nextRoute:Record<string,string>={setup:'/provider/category',category:'/provider/services',services:'/provider/schedule',schedule:'/provider/home'};
  readonly days=['شنبه','یکشنبه','دوشنبه','سه‌شنبه','چهارشنبه','پنجشنبه','جمعه'].map((label,i)=>{const d=workHours()[i];return {label,enabled:new FormControl(d.enabled,{nonNullable:true}),start:new FormControl(d.start,{nonNullable:true}),end:new FormControl(d.end,{nonNullable:true}),second:new FormControl(d.second,{nonNullable:true}),start2:new FormControl(d.start2,{nonNullable:true}),end2:new FormControl(d.end2,{nonNullable:true})};});
  readonly editingDay=signal<string|null>(null);
  displayTime(value:string){return persianTime(value);}
  readonly hoursError=signal('');
  readonly holidays=signal<string[]>([]);
  readonly holidayDate=new FormControl('',{nonNullable:true});
  readonly scheduleReady=signal(false);
  holidayLabel(value:string){const d=parseDay(value);return d?jalaliFormat.format(d):value;}
  addHoliday(){const value=this.holidayDate.value;if(!parseDay(value)||this.holidays().includes(value)||this.holidays().length>=366)return;this.holidays.update(x=>[...x,value].sort());this.holidayDate.setValue('');this.notice.set('');}
  removeHoliday(value:string){this.holidays.update(x=>x.filter(d=>d!==value));this.notice.set('');}
  private setDays(values:ReturnType<typeof workHours>){this.days.forEach((d,i)=>{const v=values[i];if(v){d.enabled.setValue(v.enabled);d.start.setValue(v.start);d.end.setValue(v.end);d.second.setValue(v.second);d.start2.setValue(v.start2);d.end2.setValue(v.end2);}});}
  async saveHours(){const values=this.days.map(d=>({enabled:d.enabled.value,start:d.start.value,end:d.end.value,second:d.second.value,start2:d.start2.value,end2:d.end2.value}));if(!validWorkHours(values)){this.hoursError.set('بازه‌های کاری باید معتبر و بدون هم‌پوشانی باشند.');this.notice.set('');return;}this.hoursError.set('');if(this.mode()==='demo'){const id=this.businessId();if(id===null||this.busy()||!this.scheduleReady())return;if(!values.some(v=>v.enabled)){this.hoursError.set('حداقل یک روز کاری انتخاب کنید.');return;}this.busy.set(true);this.error.set('');this.notice.set('');try{if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/work-schedule`,{days:values,holidays:this.holidays()});else await this.api.post(`/businesses/${id}/work-schedule`,{days:values,holidays:this.holidays()});this.notice.set('برنامه کاری و تعطیلات ذخیره شدند.');}catch{this.hoursError.set('ذخیره برنامه کاری ناموفق بود. تداخل با نوبت‌های ثبت‌شده یا ارتباط سرور را بررسی کنید.');}finally{this.busy.set(false);}return;}workHours.set(values);this.save();}
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
