import {recurrenceClock,isRecurrenceUpcoming} from '../recurrence/domain/service-recurrence';
import { Component, computed, inject, input, signal } from '@angular/core';
import { WeeklyDueRing } from '../shared/weekly-due-ring';
import { IranMap } from '../shared/iran-map';
import {storedBusinessPoint} from '../shared/domain/iran-map-model';
import { RoleGuide } from '../shared/role-guide';
import { BookingPanel } from '../bookings/ui/booking-panel';
import { RecentBookings } from './recent-bookings/ui/recent-bookings';
import { FormControl } from '@angular/forms';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { RouterLink } from '@angular/router';
import { OperationsApi, OperationBusiness, CustomerRecurring, OperationVisit } from '../live/operations-api';
import { IdentityApi } from '../access/identity-api';
import { WorkspaceApi } from '../live/workspace-api';
import { isInCurrentWeek } from './domain/business-directory-model';
import { jalaliFormat, parseDay, isoDay } from '../shared/domain/jalali-date';

type RowId=number|string;
interface Business { id:RowId; name:string; categoryId:RowId; categoryName:string; city:string; address:string; latitude?:number|null; longitude?:number|null; enabled:boolean; weekdays:number;isSaved?:boolean;hasPhoto?:boolean;mainCategoryId?:string|null;mainCategoryName?:string|null }
interface History { id:RowId; businessId:RowId; serviceId:RowId; service:string; date:string; baseDue:string; nextDate:string; suggestedDue:string; customerOverride:string|null; effectiveDue:string; customFields:{id:RowId;label:string;value:string}[]; remindersEnabled?:boolean; recurringActive?:boolean; visitedAtUtc?:string|null; baseDueAtUtc?:string|null; providerDueAtUtc?:string|null; suggestedDueAtUtc?:string|null; effectiveDueAtUtc?:string|null }
interface BusinessSchedule {workIntervals:{weekday:number;ordinal:number;start:string;end:string}[];holidays:string[]}
interface CustomerData { businesses:Business[]; visits:History[] }

// Keep the static design preview separate from the connected demo.
export class CustomerConnection {
  readonly mode=signal<'loading'|'preview'|'connected'|'error'>('loading');
  private readonly api=inject(WorkspaceApi);
  constructor(){void this.detect();}
  async detect(){this.mode.set('loading');try{const status=await this.api.status();this.mode.set(status.workspace||status.ready?'connected':'error');}catch(error){this.mode.set('error');}}
}

@Component({selector:'pertime-customer-connected',imports:[RouterLink,JalaliPicker,BookingPanel,WeeklyDueRing,RoleGuide,IranMap,RecentBookings],templateUrl:'./customer-connected.html',styleUrls:['./customer-home.scss','./customer-connected.scss']})
export class CustomerConnected {
  readonly page=input.required<string>();
  readonly businessId=input<string|null>(null);
  private readonly api=inject(WorkspaceApi);
  private readonly operations=inject(OperationsApi);
  private readonly identity=inject(IdentityApi);
  readonly local=signal(true);
  readonly preferences=signal<{weekdays:number;enabled:boolean;leadDays:number|null;smsEnabled:boolean}|null>(null);
  readonly preferenceDraft=signal<{weekdays:number;enabled:boolean;leadDays:number|null;smsEnabled:boolean}>({weekdays:0,enabled:true,leadDays:null,smsEnabled:false});
  readonly data=signal<CustomerData>({businesses:[],visits:[]});
  readonly busy=signal(false);
  readonly error=signal('');
  readonly ready=signal(false);
  readonly query=signal('');
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly business=computed(()=>this.data().businesses.find(b=>String(b.id)===this.businessId()));
  readonly businessLocation=computed(()=>storedBusinessPoint(this.business()?.latitude,this.business()?.longitude));
  readonly workSchedule=signal<BusinessSchedule|null>(null);
  readonly detailServices=signal<{id:RowId;name:string}[]>([]);
  readonly weekDays=['شنبه','یکشنبه','دوشنبه','سه‌شنبه','چهارشنبه','پنجشنبه','جمعه'];
  workingHours(day:number){return (this.workSchedule()?.workIntervals??[]).filter(i=>i.weekday===day).map(i=>this.localizedTime(i.start)+' تا '+this.localizedTime(i.end)).join('، ')||'روز غیرکاری';}
  localizedTime(value:string){return value.slice(0,5).replace(/[0-9]/g,x=>'۰۱۲۳۴۵۶۷۸۹'[Number(x)]);}
  readonly futureHolidays=computed(()=>(this.workSchedule()?.holidays??[]).filter(h=>h>=isoDay(new Date())).slice(0,5));
  async setBusinessActive(b:Business){if(this.local()||this.busy()||!this.ready())return;
    await this.saveProduction('/customer/businesses/'+encodeURIComponent(String(b.id))+'/reminder-enabled',{enabled:!b.enabled});
  }
  readonly failedPhotos=signal<ReadonlySet<RowId>>(new Set());
  photoUrl(id:RowId){return (this.local()?this.api:this.operations).businessPhotoUrl('customer',String(id));}
  photoFailed(id:RowId){this.failedPhotos.update(old=>new Set([...old,id]));}
  readonly history=computed(()=>this.data().visits.filter(v=>v.businessId===this.business()?.id));
  readonly recurrenceClock=recurrenceClock;
  readonly upcoming=computed(()=>this.data().visits.filter(v=>isRecurrenceUpcoming(v.effectiveDue,v.effectiveDueAtUtc,new Date())&&v.remindersEnabled!==false&&this.data().businesses.some(b=>b.id===v.businessId&&b.enabled)).slice().sort((a,b)=>(a.effectiveDueAtUtc??a.effectiveDue).localeCompare(b.effectiveDueAtUtc??b.effectiveDue)));
  readonly todayOnly=signal(false);
  readonly showDueFilters=signal(false);
  businessFor(id:RowId){return this.data().businesses.find(b=>b.id===id);}
  readonly week=computed(()=>this.upcoming().filter(v=>{const d=parseDay(v.effectiveDue);return !!d&&isInCurrentWeek(d,new Date());}));
  readonly weekServices=computed(()=>[...new Set(this.week().map(v=>v.service))]);
  readonly shownDue=computed(()=>this.upcoming().filter(v=>(!this.todayOnly()||v.effectiveDue===isoDay(new Date()))&&`${this.name(v.businessId)} ${v.service}`.includes(this.query().trim())));
  readonly weekdays=[{label:'شنبه',bit:6},{label:'یکشنبه',bit:0},{label:'دوشنبه',bit:1},{label:'سه‌شنبه',bit:2},{label:'چهارشنبه',bit:3},{label:'پنجشنبه',bit:4},{label:'جمعه',bit:5}];
  readonly editing=signal<RowId|null>(null);
  readonly overrideDate=new FormControl('',{nonNullable:true});
  minDate(v:History){const next=parseDay(v.date);if(next)next.setDate(next.getDate()+1);return [isoDay(new Date()),next?isoDay(next):''].sort().at(-1)??'';}
  edit(v:History){this.editing.set(v.id);this.overrideDate.setValue(v.customerOverride??v.effectiveDue);}
  isPreferred(b:Business,bit:number){return (b.weekdays & (1<<bit))!==0;}
  async setWeekday(b:Business,bit:number){await this.save('/customer/businesses/'+b.id+'/weekdays',{weekdays:b.weekdays^(1<<bit)});}
  async saveDue(v:History,reset=false){
    const value=reset?null:this.overrideDate.value;
    if(!reset&&(!value||value<this.minDate(v)))return;
    if(this.local())await this.save('/customer/visits/'+v.id+'/due-date',{overrideDate:value});
    else if(v.recurringActive)await this.saveProduction('/customer/businesses/'+encodeURIComponent(String(v.businessId))+'/visits/'+encodeURIComponent(String(v.id))+'/due-date',{overrideDate:value,reset});
  }
  draftPreferred(bit:number){return (this.preferenceDraft().weekdays & (1<<bit))!==0;}
  toggleDraft(bit:number){this.preferenceDraft.update(p=>({...p,weekdays:p.weekdays^(1<<bit)}));}
  setLead(raw:string){const lead=Number(raw);this.preferenceDraft.update(p=>({...p,leadDays:raw&&Number.isInteger(lead)&&lead>=1&&lead<=30?lead:null}));}
  async savePreferences(){
    const b=this.business(),p=this.preferenceDraft();
    if(!b||p.leadDays===null)return;
    await this.saveProduction('/customer/businesses/'+encodeURIComponent(String(b.id))+'/preferences',p);
  }
  private async saveProduction(path:string,body:object){
    if(this.local()||this.busy()||!this.ready())return;
    this.busy.set(true);this.error.set('');
    try{await this.operations.post(path,body);await this.loadOperations();this.editing.set(null);}
    catch{this.error.set('ذخیره تنظیمات ناموفق بود. دوباره تلاش کنید.');}
    finally{this.busy.set(false);}
  }
  private async save(path:string,body:object){if(!this.local()||this.busy()||!this.ready())return;this.busy.set(true);this.error.set('');try{await this.api.post(path,body);this.data.set(await this.api.get<CustomerData>('/customer/businesses'));this.editing.set(null);}catch{this.error.set('ذخیره موعد یا روز ترجیحی ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}}
  constructor(){void this.reload();}
  date(value:string){const day=parseDay(value);return day?jalaliFormat.format(day):'—';}
  name(id:RowId){return this.data().businesses.find(b=>b.id===id)?.name??'—';}
  async reload(){if(this.busy())return;this.busy.set(true);this.error.set('');this.ready.set(false);this.data.set({businesses:[],visits:[]});this.failedPhotos.set(new Set());this.workSchedule.set(null);this.detailServices.set([]);this.preferences.set(null);try{
    const status=await this.api.status();this.local.set(status.workspace===true);
    if(this.local()){
      this.data.set(await this.api.get<CustomerData>('/customer/businesses'));
      const id=this.businessId();
      if(this.page()==='details'&&id&&this.business()){
        const {schedule,services}=await this.api.get<{services:{id:RowId;name:string}[];schedule:{days:{enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}[];holidays:string[]}}>('/customer/businesses/'+encodeURIComponent(id)+'/booking-options');
        this.detailServices.set(services);this.workSchedule.set({holidays:schedule.holidays,workIntervals:schedule.days.flatMap((d,weekday)=>d.enabled?[{weekday,ordinal:0,start:d.start,end:d.end},...(d.second?[{weekday,ordinal:1,start:d.start2,end:d.end2}]:[])]:[])});
      }
    }else await this.loadOperations();
    this.ready.set(true);
  }catch{this.error.set('دریافت اطلاعات ناموفق بود. ورود با نقش مشتری را بررسی کنید.');}finally{this.busy.set(false);}}
  private async loadOperations(){
    if((await this.identity.me()).role!=='customer')throw new Error('Wrong role');
    const businesses=await this.operations.list<OperationBusiness>('/customer/businesses');
    const obligations=await this.operations.list<CustomerRecurring>('/customer/recurring');
    const rows:Business[]=businesses.map(b=>({id:b.id,name:b.name,categoryId:b.categoryId??'',categoryName:b.categoryName??'',isSaved:b.isSaved===true,hasPhoto:b.hasPhoto===true,mainCategoryId:b.mainCategoryId,mainCategoryName:b.mainCategoryName,city:b.city,address:b.address,latitude:b.latitude,longitude:b.longitude,enabled:!b.isMuted,weekdays:obligations.find(r=>r.businessId===b.id)?.weekdays??0}));
    const due:History[]=obligations.map(r=>({id:r.visitId,businessId:r.businessId,serviceId:r.serviceId,service:r.serviceName,date:r.visitedOn,baseDue:r.baseDue,nextDate:r.providerDue,suggestedDue:r.suggestedDue,effectiveDue:r.effectiveDue,customerOverride:r.customerOverride,customFields:[],remindersEnabled:r.remindersEnabled,recurringActive:true,visitedAtUtc:r.visitedAtUtc,baseDueAtUtc:r.baseDueAtUtc,providerDueAtUtc:r.providerDueAtUtc,suggestedDueAtUtc:r.suggestedDueAtUtc,effectiveDueAtUtc:r.effectiveDueAtUtc}));
    if(this.page()==='details'&&rows.some(b=>String(b.id)===this.businessId())){
      const businessId=this.businessId()!;
      const [history,preferences,schedule]=await Promise.all([
        this.operations.list<OperationVisit>('/customer/businesses/'+encodeURIComponent(businessId)+'/visit-history'),
        this.operations.get<{weekdays:number;enabled:boolean;leadDays:number|null;smsEnabled:boolean}>('/customer/businesses/'+encodeURIComponent(businessId)+'/preferences'),
        this.operations.get<BusinessSchedule&{services:{id:RowId;name:string}[]}>('/customer/businesses/'+encodeURIComponent(businessId)+'/booking-options')
      ]);
      this.preferences.set(preferences);this.preferenceDraft.set(preferences);this.workSchedule.set(schedule);this.detailServices.set(schedule.services);
      this.data.set({businesses:rows,visits:history.map(v=>{const current=due.find(r=>r.id===v.id);return current?{...current,customFields:v.customFields??[]}:{id:v.id,businessId,serviceId:'',service:v.serviceName,date:v.visitedOn,baseDue:v.baseDue,nextDate:v.providerDue,suggestedDue:v.providerDue,effectiveDue:v.providerDue,customerOverride:null,customFields:v.customFields??[],visitedAtUtc:v.visitedAtUtc,baseDueAtUtc:v.baseDueAtUtc,providerDueAtUtc:v.providerDueAtUtc,suggestedDueAtUtc:v.providerDueAtUtc,effectiveDueAtUtc:v.providerDueAtUtc};})});
    }else{
      this.data.set({businesses:rows,visits:due});
    }

  }
  async toggleSaved(b:Business){
    if(this.local()||this.busy()||!this.ready())return;
    this.busy.set(true);this.error.set('');
    const saved=!b.isSaved;
    try{await this.operations.post('/customer/businesses/'+encodeURIComponent(String(b.id))+'/saved',{saved});
      this.data.update(d=>({...d,businesses:d.businesses.map(x=>x.id===b.id?{...x,isSaved:saved}:x)}));
    }catch{this.error.set('ذخیره نشان کسب‌وکار ناموفق بود.');}
    finally{this.busy.set(false);}
  }
  async toggle(b:Business){if(!this.local()||this.busy()||!this.ready())return;this.busy.set(true);this.error.set('');try{await this.api.post('/customer/businesses/'+b.id+'/enabled',{enabled:!b.enabled});this.data.update(d=>({...d,businesses:d.businesses.map(x=>x.id===b.id?{...x,enabled:!b.enabled}:x)}));}catch{this.error.set('ذخیره وضعیت ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}}
}
