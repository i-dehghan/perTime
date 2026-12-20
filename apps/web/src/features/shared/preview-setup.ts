import { DemoCatalogApi, NamedRow, ServiceRow } from '../live/demo-catalog-api';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf } from '../shared/preview-catalog-model';
import { customer, provider } from '../design-preview/preview-screens';
import { workHours, businessDraft, businessCategory, businessServices, customerDraft, businessLocationDraft } from '../design-preview/preview-state';
import { validWorkHours } from '../design-preview/preview-interactions';
import { IranMap } from './iran-map';
import type { GeoPoint } from './iran-map-model';

@Component({selector:'pertime-preview-setup',imports:[RouterLink,ReactiveFormsModule,IranMap],templateUrl:'./preview-setup.html'})
export class PreviewSetup {
  private readonly api=inject(DemoCatalogApi);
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
  readonly businesses=signal<NamedRow[]>([]);
  readonly businessId=signal<number|null>(null);
  readonly serverCategories=signal<NamedRow[]>([]);
  readonly serverCategory=signal<number|null>(null);
  readonly serverServices=signal<ServiceRow[]>([]);
  readonly serviceName=new FormControl('',{nonNullable:true});
  readonly interval=new FormControl(30,{nonNullable:true});
  constructor(){void this.load();}
  async load(){
    if(this.role!=='provider'||!['setup','edit','category','services'].includes(this.key)){this.mode.set('preview');return;}
    this.mode.set('loading');this.error.set('');
    try{
      const status=await this.api.status();
      if(!status.demo){this.mode.set('preview');return;}
      this.businesses.set(await this.api.get<NamedRow[]>('/businesses'));
      this.serverCategories.set(await this.api.get<NamedRow[]>('/categories'));
      this.mode.set('demo');
      if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);
    }catch{this.mode.set('error');this.error.set('دریافت اطلاعات ناموفق بود. ورود خدمات‌دهنده و اتصال سرور را بررسی کنید.');}
  }
  async selectBusiness(id:number|null){
    if(this.busy())return;
    this.businessId.set(id);this.serverCategory.set(null);this.serverServices.set([]);this.notice.set('');this.error.set('');
    for(const field of this.fields)field.control.setValue('');this.selectedLocation.set(null);
    if(id===null)return;
    this.busy.set(true);
    try{
      const profile=await this.api.get<{firstName:string;lastName:string;province:string;city:string;address:string;latitude:number|null;longitude:number|null;categoryId:number|null}|null>(`/businesses/${id}/profile`);
      const values=[profile?.firstName,profile?.lastName,this.businesses().find(b=>b.id===id)?.name,profile?.province,profile?.city,profile?.address];
      this.fields.forEach((f,i)=>f.control.setValue(values[i]??''));
      if(profile?.latitude!=null&&profile.longitude!=null)this.selectedLocation.set({lat:profile.latitude,lng:profile.longitude});
      this.serverCategory.set(profile?.categoryId??null);
      this.serverServices.set(await this.api.get<ServiceRow[]>(`/businesses/${id}/services`));
    }catch{this.businessId.set(null);this.error.set('دریافت مشخصات کسب‌وکار ناموفق بود.');}finally{this.busy.set(false);}
  }
  async saveProfile(){
    if(this.busy()||this.mode()!=='demo')return;
    const [firstName,lastName,name,province,city,address]=this.fields.map(f=>f.control.value.trim());
    if(!firstName||!lastName||!name||!province||!city||!address){this.error.set('تمام اطلاعات را وارد کنید.');return;}
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{
      const point=this.selectedLocation();
      const result=await this.api.post('/businesses/profile',{id:this.businessId(),firstName,lastName,name,province,city,address,latitude:point?.lat??null,longitude:point?.lng??null}) as {id:number};
      this.businessId.set(result.id);this.businesses.set(await this.api.get<NamedRow[]>('/businesses'));
      this.notice.set('مشخصات کسب‌وکار در سرور ذخیره شد.');
    }catch{this.error.set('ذخیره اطلاعات ناموفق بود. پیش از تلاش مجدد فهرست را تازه کنید.');}finally{this.busy.set(false);}
  }
  async saveCategory(id:number){
    if(this.busy()||this.businessId()===null)return;
    this.busy.set(true);this.error.set('');
    try{await this.api.post(`/businesses/${this.businessId()}/category`,{categoryId:id});this.serverCategory.set(id);}catch{this.error.set('ذخیره دسته‌بندی ناموفق بود. ابتدا مشخصات کسب‌وکار را ذخیره کنید.');}finally{this.busy.set(false);}
  }
  async addService(){
    const id=this.businessId(),categoryId=this.serverCategory(),name=this.serviceName.value.trim(),intervalDays=this.interval.value;
    if(this.busy()||id===null||categoryId===null)return;
    if(!name||name.length>120||!Number.isInteger(intervalDays)||intervalDays<1||intervalDays>3650){this.error.set('نام و تناوب معتبر وارد کنید.');return;}
    this.busy.set(true);this.error.set('');
    try{await this.api.post(`/businesses/${id}/services`,{name,categoryId,intervalDays});this.serviceName.setValue('');this.serverServices.set(await this.api.get<ServiceRow[]>(`/businesses/${id}/services`));}catch{this.error.set('ثبت یا دریافت خدمات ناموفق بود.');}finally{this.busy.set(false);}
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
  readonly hoursError=signal('');
  saveHours(){const values=this.days.map(d=>({enabled:d.enabled.value,start:d.start.value,end:d.end.value,second:d.second.value,start2:d.start2.value,end2:d.end2.value}));if(!validWorkHours(values)){this.hoursError.set('بازه‌های کاری باید معتبر و بدون هم‌پوشانی باشند.');this.notice.set('');return;}workHours.set(values);this.hoursError.set('');this.save();}
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
