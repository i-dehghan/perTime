import {recurrenceUnit,recurrenceUnits,recurrenceLabel,recurrenceMaximum,validRecurrence,type RecurrenceUnit} from '../recurrence/domain/service-recurrence';
import { OperationsApi, OperationBusiness } from '../live/operations-api';
import { WorkspaceApi, NamedRow, ServiceRow, FieldDefinition } from '../live/workspace-api';
import { Component, ElementRef, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { PersianTimePicker } from './persian-time-picker';
import { ScrollNumberPicker } from './scroll-number-picker';
import { persianTime } from './domain/persian-time-model';
import { jalaliFormat,parseDay } from './domain/jalali-date';
import { NgTemplateOutlet } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf, splitOptions } from '../catalog/domain/preview-catalog-model';
import { customer, provider } from '../design-preview/preview-screens';
import { workHours, businessDraft, businessCategory, businessServices, customerDraft, businessLocationDraft } from '../design-preview/preview-state';
import { validWorkHours } from '../design-preview/preview-interactions';
import { IranMap } from './iran-map';
import { PreviewDialog } from './preview-dialog';
import type { GeoPoint } from './domain/iran-map-model';

type CatalogService={id:number|string;categoryId:number|string;name:string;intervalDays:number;recurrenceUnit?:RecurrenceUnit;isActive?:boolean;durationMinutes?:number|null};
type ServiceField={id:number|string;serviceId:number|string;label:string;type:'text'|'number'|'select';required:false;options:string[];isActive:boolean;isShadowed?:boolean};
type InheritedField=Omit<FieldDefinition,'id'|'categoryId'>&{id:number|string;categoryId:number|string};
@Component({selector:'pertime-preview-setup',imports:[RouterLink,ReactiveFormsModule,IranMap,JalaliPicker,PersianTimePicker,ScrollNumberPicker,NgTemplateOutlet,PreviewDialog],templateUrl:'./preview-setup.html'})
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
      : {home:'/provider/home',onboarding:'/',setup:'/provider/home',category:'/provider/profile',services:'/provider/profile',schedule:'/provider/profile',visit:'/provider/clients',history:'/provider/clients',recharge:'/provider/wallet',wallet:'/provider/profile',edit:'/provider/profile',contacts:'/provider/messages',chat:'/provider/messages'};
    if(this.role==='provider'&&this.key==='services'&&this.route.snapshot.queryParamMap.get('from')==='category')return '/provider/category';
    if(this.role==='provider'&&this.route.snapshot.queryParamMap.get('from')==='setup'){
      if(this.key==='category')return '/provider/setup';
      if(this.key==='services')return '/provider/category';
      if(this.key==='schedule')return '/provider/services';
    }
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
  readonly serverServices=signal<CatalogService[]>([]);
  readonly filteredServerServices=computed(()=>this.serverServices().filter(s=>s.name.includes(this.query().trim())));
  readonly draftCategory=signal<number|string|null>(null);
  readonly categoryDialog=signal(false);
  readonly categoryFilter=signal('');
  readonly categoryCountFormat=new Intl.NumberFormat('fa-IR');
  readonly setupFlow=this.route.snapshot.queryParamMap.get('from')==='setup'||this.key==='setup';
  readonly categoryQuery=()=>({businessId:this.businessId(),...(this.setupFlow?{from:'setup'}:{})});
  readonly visibleCategories=computed(()=>this.serverCategories().filter(c=>this.categoryLabel(c).includes(this.categoryFilter().trim())));
  readonly categoryTransitionServices=computed(()=>this.serverServices().filter(s=>String(s.categoryId)!==String(this.draftCategory())));
  readonly conflictingServices=computed(()=>this.draftCategory()===null?[]:this.serverServices().filter(s=>s.isActive!==false&&String(s.categoryId)!==String(this.draftCategory())));
  readonly currentCategoryName=computed(()=>this.categoryName(this.serverCategory()));
  readonly activeServicesCount=computed(()=>this.serverServices().filter(s=>s.isActive!==false).length);
  readonly hasActiveService=computed(()=>this.serverServices().some(s=>s.isActive!==false&&String(s.categoryId)===String(this.serverCategory())));
  readonly editingServiceId=signal<number|string|null>(null);
  readonly fieldsServiceId=signal<number|string|null>(null);
  readonly serviceFields=signal<ServiceField[]>([]);
  readonly inheritedFields=signal<InheritedField[]>([]);
  readonly fieldService=computed(()=>this.serverServices().find(s=>s.id===this.fieldsServiceId())??null);
  readonly canAddField=computed(()=>this.fieldService()?.isActive===true&&String(this.fieldService()?.categoryId)===String(this.serverCategory()));
  readonly fieldLabel=new FormControl('',{nonNullable:true});
  readonly fieldType=new FormControl<'text'|'number'|'select'>('text',{nonNullable:true});
  readonly fieldOptions=new FormControl('',{nonNullable:true});

  private creationRequest:string|null=null;
  readonly serviceName=new FormControl('',{nonNullable:true});
  readonly interval=new FormControl<number|null>(30);
  readonly serviceDuration=new FormControl(0,{nonNullable:true});
  durationText(minutes?:number|null){return minutes?minutes.toLocaleString("fa-IR")+" دقیقه":"طبق برنامه کاری";}
  categoryLabel(c:{id:number|string;name:string;parentId?:number|string|null}){const parent=this.serverCategories().find(p=>p.id===c.parentId);return parent?parent.name+' / '+c.name:c.name;}
  categoryName(id:number|string|null){const row=this.serverCategories().find(c=>String(c.id)===String(id));return row?this.categoryLabel(row):'انتخاب نشده';}
  chooseServerCategory(id:number|string){
    if(this.busy()||this.businessId()===null||this.serverCategory()===id||!this.serverCategories().some(c=>c.id===id))return;
    this.draftCategory.set(id);this.error.set('');this.notice.set('');this.categoryDialog.set(true);
  }
  cancelCategoryChange(){
    if(this.busy())return;
    this.draftCategory.set(this.serverCategory());this.categoryDialog.set(false);
    this.error.set('');this.notice.set('');
  }
  readonly recurrenceUnits=recurrenceUnits;readonly recurrenceLabel=recurrenceLabel;readonly intervalUnit=signal<RecurrenceUnit>('day');
  readonly recurrenceMax=computed(()=>recurrenceMaximum(this.intervalUnit()));
  setIntervalUnit(value:string){this.intervalUnit.set(recurrenceUnit(value));if(!validRecurrence(this.interval.value,this.intervalUnit()))this.interval.reset();}
  private resetInterval(){this.intervalUnit.set('day');this.interval.setValue(this.productionSchedule()?this.serverCategories().find(c=>c.id===this.serverCategory())?.defaultIntervalDays??null:30);}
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
        const selected=this.route.snapshot.queryParamMap.get('businessId')??this.operations.selectedBusinessId;
        if(selected&&this.businesses().some(b=>b.id===selected))await this.selectBusiness(selected);else if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);
        return;
      }
      this.productionSchedule.set(false);
      this.businesses.set(await this.api.get<NamedRow[]>('/businesses'));
      this.serverCategories.set(await this.api.get<NamedRow[]>('/categories'));
      this.mode.set('demo');
      const requested=this.route.snapshot.queryParamMap.get('businessId');const selected=requested?Number(requested):this.api.selectedBusinessId;
      if(selected!==null&&this.businesses().some(b=>b.id===selected))await this.selectBusiness(selected);else if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);
    }catch(error){this.mode.set('error');this.error.set('دریافت اطلاعات ناموفق بود. ورود خدمات‌دهنده و اتصال سرور را بررسی کنید.');}
  }
  async selectBusiness(value:number|string|null){
    const id=value===null?null:this.productionSchedule()?String(value):Number(value);
    if(this.busy())return;
    this.businessId.set(id);this.hasPhoto.set(false);this.photoNotice.set('');this.serverCategory.set(null);this.draftCategory.set(null);this.categoryDialog.set(false);this.categoryFilter.set('');this.serverServices.set([]);this.cancelServiceEdit();this.closeServiceFields();this.notice.set('');this.error.set('');
    for(const field of this.fields)field.control.setValue('');this.selectedLocation.set(null);
    this.holidays.set([]);this.scheduleReady.set(false);this.editingDay.set(null);
    if(this.key==='schedule')this.setDays(workHours().map(d=>({...d,enabled:false,second:false})));
    if(id===null)return;
    if(typeof id==='number')this.api.selectedBusinessId=id;else this.operations.selectedBusinessId=id;
    this.busy.set(true);
    try{
      if(this.key==='schedule'){const schedule=this.productionSchedule()?await this.operations.get<{days:ReturnType<typeof workHours>;holidays:string[];slotMinutes:number}>(`/provider/businesses/${id}/work-schedule`):await this.api.get<{days:ReturnType<typeof workHours>;holidays:string[];slotMinutes:number}>(`/businesses/${id}/work-schedule`);this.setDays(schedule.days);this.holidays.set(schedule.holidays);this.slotMinutes.setValue(schedule.slotMinutes??60);this.scheduleReady.set(true);return;}
      const path=`/businesses/${id}/profile`;
      type Profile={firstName:string;lastName:string;province:string;city:string;address:string;latitude:number|null;longitude:number|null;categoryId:number|string|null;hasPhoto?:boolean}|null;
      const profile=this.productionSchedule()?await this.operations.get<Profile>('/provider'+path):await this.api.get<Profile>(path);
      const values=[profile?.firstName,profile?.lastName,this.businesses().find(b=>b.id===id)?.name,profile?.province,profile?.city,profile?.address];
      this.fields.forEach((f,i)=>f.control.setValue(values[i]??''));
      if(profile?.latitude!=null&&profile.longitude!=null)this.selectedLocation.set({lat:profile.latitude,lng:profile.longitude});
      this.hasPhoto.set(profile?.hasPhoto===true);this.serverCategory.set(profile?.categoryId??null);this.draftCategory.set(profile?.categoryId??null);this.resetInterval();
      await this.refreshServices(id);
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
  private async refreshServices(id:number|string){
    this.serverServices.set(this.productionSchedule()?await this.operations.get<CatalogService[]>(`/provider/businesses/${id}/service-catalog`):await this.api.get<(ServiceRow & {isActive?:boolean})[]>(`/businesses/${id}/service-catalog`));
  }
  async saveCategory(){
    const id=this.draftCategory(),business=this.businessId();
    if(this.busy()||!this.categoryDialog()||business===null||id===null||id===this.serverCategory()||!this.serverCategories().some(c=>c.id===id))return;
    if(this.conflictingServices().length){this.error.set('ابتدا خدمات فعال دسته قبلی را غیرفعال کنید. سوابق قبلی حذف نمی‌شوند.');return;}
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{
      if(this.productionSchedule())await this.operations.post(`/provider/businesses/${business}/category`,{categoryId:id});else await this.api.post(`/businesses/${business}/category`,{categoryId:id});
      this.serverCategory.set(id);this.resetInterval();this.categoryDialog.set(false);this.notice.set('دسته‌بندی کسب‌وکار ذخیره شد.');
      try{await this.refreshServices(business);}catch{this.error.set('دسته‌بندی ذخیره شد، اما دریافت خدمات ناموفق بود. صفحه را تازه کنید.');}
    }catch(error){const status=(error as {status?:number,error?:{reason?:string}})?.status;
      const reason=(error as {error?:{reason?:string}})?.error?.reason;
      this.error.set(reason==='profile_required'?'ابتدا مشخصات کسب‌وکار را ذخیره کنید.':status===409?'خدمات فعال این کسب‌وکار با دسته جدید سازگار نیستند. ابتدا آن‌ها را غیرفعال کنید.':'ذخیره دسته‌بندی ناموفق بود. اتصال سرور و کسب‌وکار انتخاب‌شده را بررسی کنید.');
    }finally{this.busy.set(false);}
  }
  private readonly element:ElementRef<HTMLElement>=inject(ElementRef);
  focusServiceForm(){this.element.nativeElement.querySelector<HTMLInputElement>('.service-form input')?.focus();}
  editService(service:CatalogService){
    if(service.isActive===false||String(service.categoryId)!==String(this.serverCategory()))return;
    this.editingServiceId.set(service.id);this.serviceName.setValue(service.name);this.intervalUnit.set(recurrenceUnit(service.recurrenceUnit));this.interval.setValue(service.intervalDays);this.serviceDuration.setValue(service.durationMinutes??0);this.error.set('');this.notice.set('');
  }
  cancelServiceEdit(){this.editingServiceId.set(null);this.serviceName.reset();this.resetInterval();this.serviceDuration.reset(0);}
  async addService(){
    const id=this.businessId(),categoryId=this.serverCategory(),name=this.serviceName.value.trim(),intervalDays=this.interval.value,editing=this.editingServiceId(),durationMinutes=this.serviceDuration.value;
    if(this.busy()||id===null||categoryId===null)return;
    if(durationMinutes!==0&&(!Number.isInteger(durationMinutes)||durationMinutes<5||durationMinutes>240)){this.error.set("مدت انجام خدمت باید بین ۵ و ۲۴۰ دقیقه باشد.");return;}
    if(!name||name.length>120||!validRecurrence(intervalDays,this.intervalUnit())){this.error.set('نام و تناوب معتبر وارد کنید.');return;}
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{
      if(editing!==null){
        if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/services/${editing}`,{name,intervalDays,durationMinutes,recurrenceUnit:this.intervalUnit()});
        else await this.api.post(`/businesses/${id}/services/${editing}`,{name,intervalDays,durationMinutes,recurrenceUnit:this.intervalUnit()});
      }
      else if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/services`,{name,categoryId,intervalDays,durationMinutes,recurrenceUnit:this.intervalUnit()});
      else await this.api.post(`/businesses/${id}/services`,{name,categoryId,intervalDays,durationMinutes,recurrenceUnit:this.intervalUnit()});
      this.cancelServiceEdit();await this.refreshServices(id);this.notice.set('خدمت ذخیره شد.');
    }catch(error){const e=error as {status?:number,error?:{reason?:string}};
      this.error.set(e?.error?.reason==='booking_history'?'این خدمت سابقه نوبت دارد؛ برای حفظ عنوان نوبت‌های قبلی، فقط تناوب آن قابل تغییر است. برای عنوان جدید خدمت دیگری ثبت کنید.':e?.status===409?'نام خدمت تکراری است یا دسته‌بندی آن تغییر کرده. در صورت غیرفعال بودن آن را فعال کنید.':'ثبت یا دریافت خدمات ناموفق بود.');
    }finally{this.busy.set(false);}
  }
  async setServiceActive(service:CatalogService){
    const id=this.businessId();if(id===null||this.busy())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{const body={isActive:service.isActive===false};
      if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/services/${service.id}/active`,body);else await this.api.post(`/businesses/${id}/services/${service.id}/active`,body);
      await this.refreshServices(id);if(this.editingServiceId()===service.id&&body.isActive===false)this.cancelServiceEdit();
      this.notice.set('وضعیت خدمت ذخیره شد؛ سوابق قبلی محفوظ است.');
    }catch(error){this.error.set((error as {status?:number})?.status===409?'ابتدا دسته‌بندی این خدمت را به عنوان دسته فعال کسب‌وکار انتخاب کنید.':'تغییر وضعیت خدمت ناموفق بود.');}finally{this.busy.set(false);}
  }
  closeServiceFields(){this.fieldsServiceId.set(null);this.serviceFields.set([]);this.inheritedFields.set([]);this.resetFieldForm();}
  private resetFieldForm(){this.fieldLabel.reset();this.fieldType.setValue('text');this.fieldOptions.reset();}
  async openServiceFields(service:CatalogService){
    const id=this.businessId();if(id===null||this.busy())return;
    this.closeServiceFields();this.fieldsServiceId.set(service.id);this.busy.set(true);this.error.set('');this.notice.set('');
    try{
      const [own,all]=this.productionSchedule()
        ? await Promise.all([this.operations.get<ServiceField[]>(this.fieldPath(id,service.id)),this.operations.get<InheritedField[]>(`/provider/categories/${service.categoryId}/fields`)])
        : await Promise.all([this.api.get<ServiceField[]>(this.fieldPath(id,service.id)),this.api.get<FieldDefinition[]>('/fields')]);
      this.serviceFields.set(own);this.inheritedFields.set(all.filter(f=>String(f.categoryId)===String(service.categoryId)));
    }catch{this.closeServiceFields();this.error.set('دریافت فیلدهای خدمت ناموفق بود.');}finally{this.busy.set(false);}
  }
  private fieldPath(id:number|string,service:number|string){return (this.productionSchedule()?'/provider':'')+`/businesses/${id}/services/${service}/fields`;}
  private async refreshServiceFields(path:string){this.serviceFields.set(this.productionSchedule()?await this.operations.get<ServiceField[]>(path):await this.api.get<ServiceField[]>(path));}
  async addServiceField(){
    const id=this.businessId(),service=this.fieldsServiceId(),label=this.fieldLabel.value.trim(),type=this.fieldType.value,options=type==='select'?splitOptions(this.fieldOptions.value):[];
    if(id===null||service===null||!this.canAddField()||this.busy())return;
    if(!label||label.length>120||(type==='select'&&options.length<2)){this.error.set('عنوان معتبر و در صورت نوع انتخابی، دست‌کم دو گزینه وارد کنید.');return;}
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{const path=this.fieldPath(id,service);if(this.productionSchedule())await this.operations.post(path,{label,type,options});else await this.api.post(path,{label,type,options});await this.refreshServiceFields(path);this.resetFieldForm();this.notice.set('فیلد اختیاری برای مراجعات جدید این خدمت ذخیره شد.');}
    catch(error){this.error.set((error as {status?:number})?.status===409?'فیلد تکراری، خدمت غیرفعال یا سقف فیلدها پر شده است.':'ثبت فیلد ناموفق بود.');}finally{this.busy.set(false);}
  }
  async setFieldActive(field:ServiceField){
    const id=this.businessId(),service=this.fieldsServiceId();
    if(id===null||service===null||field.serviceId!==service||this.busy())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{const path=this.fieldPath(id,service),body={isActive:!field.isActive};if(this.productionSchedule())await this.operations.post(path+'/'+field.id+'/active',body);else await this.api.post(path+'/'+field.id+'/active',body);await this.refreshServiceFields(path);this.notice.set('فیلد به‌روز شد؛ سوابق قبلی بدون تغییر باقی می‌مانند.');}
    catch{this.error.set('تغییر وضعیت فیلد ناموفق بود. دسته و فعال بودن خدمت را بررسی کنید.');}finally{this.busy.set(false);}
  }
  fieldTypeName(type:string){return type==='number'?'عددی':type==='select'?'انتخابی':'متنی';}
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
  readonly slotMinutes=new FormControl(60,{nonNullable:true});
  readonly holidays=signal<string[]>([]);
  readonly holidayDate=new FormControl('',{nonNullable:true});
  readonly scheduleReady=signal(false);
  holidayLabel(value:string){const d=parseDay(value);return d?jalaliFormat.format(d):value;}
  addHoliday(){const value=this.holidayDate.value;if(!parseDay(value)||this.holidays().includes(value)||this.holidays().length>=366)return;this.holidays.update(x=>[...x,value].sort());this.holidayDate.setValue('');this.notice.set('');}
  removeHoliday(value:string){this.holidays.update(x=>x.filter(d=>d!==value));this.notice.set('');}
  private setDays(values:ReturnType<typeof workHours>){this.days.forEach((d,i)=>{const v=values[i];if(v){d.enabled.setValue(v.enabled);d.start.setValue(v.start);d.end.setValue(v.end);d.second.setValue(v.second);d.start2.setValue(v.start2);d.end2.setValue(v.end2);}});}
  async saveHours(){if(!Number.isInteger(this.slotMinutes.value)||this.slotMinutes.value<5||this.slotMinutes.value>240){this.hoursError.set('مدت نوبت باید بین ۵ تا ۲۴۰ دقیقه باشد.');return;}const values=this.days.map(d=>({enabled:d.enabled.value,start:d.start.value,end:d.end.value,second:d.second.value,start2:d.start2.value,end2:d.end2.value}));if(!validWorkHours(values)){this.hoursError.set('بازه‌های کاری باید معتبر و بدون هم‌پوشانی باشند.');this.notice.set('');return;}this.hoursError.set('');if(this.mode()==='demo'){const id=this.businessId();if(id===null||this.busy()||!this.scheduleReady())return;if(!values.some(v=>v.enabled)){this.hoursError.set('حداقل یک روز کاری انتخاب کنید.');return;}this.busy.set(true);this.error.set('');this.notice.set('');try{if(this.productionSchedule())await this.operations.post(`/provider/businesses/${id}/work-schedule`,{days:values,holidays:this.holidays(),slotMinutes:this.slotMinutes.value});else await this.api.post(`/businesses/${id}/work-schedule`,{days:values,holidays:this.holidays(),slotMinutes:this.slotMinutes.value});this.notice.set('برنامه کاری و تعطیلات ذخیره شدند.');}catch{this.hoursError.set('ذخیره برنامه کاری ناموفق بود. تداخل با نوبت‌های ثبت‌شده یا ارتباط سرور را بررسی کنید.');}finally{this.busy.set(false);}return;}workHours.set(values);this.save();}
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
