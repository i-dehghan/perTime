import {recurrenceClock,isRecurrenceUpcoming} from '../../recurrence/domain/service-recurrence';
import { Component, computed, inject, input, signal } from '@angular/core';
import { WeeklyDueRing } from '../../shared/weekly-due-ring';
import { IranMap } from '../../shared/iran-map';
import {storedBusinessPoint} from '../../shared/domain/iran-map-model';
import { RoleGuide } from '../../shared/ui/role-guide';
import { BookingPanel } from '../../bookings/ui/booking-panel';
import { RecentBookings } from '../recent-bookings/ui/recent-bookings';
import { FormControl } from '@angular/forms';
import { JalaliPicker } from '../../design-preview/jalali-picker';
import { RouterLink } from '@angular/router';
import { CUSTOMER_PORT } from '../infrastructure/http-customer-port';
import { CustomerUseCases } from '../application/customer-use-cases';
import type { RowId,Business,History,BusinessSchedule,CustomerData,Preferences } from '../domain/connected-customer';
import { isInCurrentWeek } from '../domain/business-directory-model';
import { jalaliFormat, parseDay, isoDay } from '../../shared/domain/jalali-date';

// Keep the static design preview separate from the connected demo.
export class CustomerConnection {
  readonly mode=signal<'loading'|'preview'|'connected'|'error'>('loading');
  private readonly api=inject(CUSTOMER_PORT);
  constructor(){void this.detect();}
  async detect(){this.mode.set('loading');try{const status=await this.api.status();this.mode.set(status.workspace||status.ready?'connected':'error');}catch(error){this.mode.set('error');}}
}

@Component({selector:'pertime-customer-connected',imports:[RouterLink,JalaliPicker,BookingPanel,WeeklyDueRing,RoleGuide,IranMap,RecentBookings],templateUrl:'./customer-connected.html',styleUrls:['./customer-home.scss','./customer-connected.scss']})
export class CustomerConnected {
  readonly page=input.required<string>();
  readonly businessId=input<string|null>(null);
  private readonly api=inject(CUSTOMER_PORT);
  private readonly useCases=new CustomerUseCases(this.api);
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
    await this.saveProduction(()=>this.api.setReminder(false,b.id,!b.enabled));
  }
  readonly failedPhotos=signal<ReadonlySet<RowId>>(new Set());
  photoUrl(id:RowId){return this.api.photoUrl(this.local(),id);}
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
  async setWeekday(b:Business,bit:number){await this.save(()=>this.api.setWeekdays(b.id,b.weekdays^(1<<bit)));}
  async saveDue(v:History,reset=false){
    const value=reset?null:this.overrideDate.value;
    if(!reset&&(!value||value<this.minDate(v)))return;
    if(this.local())await this.save(()=>this.api.setDue(true,v,value,reset));
    else if(v.recurringActive)await this.saveProduction(()=>this.api.setDue(false,v,value,reset));
  }
  draftPreferred(bit:number){return (this.preferenceDraft().weekdays & (1<<bit))!==0;}
  toggleDraft(bit:number){this.preferenceDraft.update(p=>({...p,weekdays:p.weekdays^(1<<bit)}));}
  setLead(raw:string){const lead=Number(raw);this.preferenceDraft.update(p=>({...p,leadDays:raw&&Number.isInteger(lead)&&lead>=1&&lead<=30?lead:null}));}
  async savePreferences(){
    const b=this.business(),p=this.preferenceDraft();
    if(!b||p.leadDays===null)return;
    await this.saveProduction(()=>this.api.setPreferences(b.id,p));
  }
  private async saveProduction(action:()=>Promise<void>){
    if(this.local()||this.busy()||!this.ready())return;
    this.busy.set(true);this.error.set('');
    try{await action();await this.loadConnected(false);this.editing.set(null);}
    catch{this.error.set('ذخیره تنظیمات ناموفق بود. دوباره تلاش کنید.');}
    finally{this.busy.set(false);}
  }
  private async save(action:()=>Promise<void>){if(!this.local()||this.busy()||!this.ready())return;this.busy.set(true);this.error.set('');try{await action();this.data.set(await this.api.connectedData(true));this.editing.set(null);}catch{this.error.set('ذخیره موعد یا روز ترجیحی ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}}
  constructor(){void this.reload();}
  date(value:string){const day=parseDay(value);return day?jalaliFormat.format(day):'—';}
  name(id:RowId){return this.data().businesses.find(b=>b.id===id)?.name??'—';}
  async reload(){if(this.busy())return;this.busy.set(true);this.error.set('');this.ready.set(false);this.data.set({businesses:[],visits:[]});this.failedPhotos.set(new Set());this.workSchedule.set(null);this.detailServices.set([]);this.preferences.set(null);try{
    const status=await this.api.status();this.local.set(status.workspace===true);
    await this.loadConnected(this.local());
    this.ready.set(true);
  }catch{this.error.set('دریافت اطلاعات ناموفق بود. ورود با نقش مشتری را بررسی کنید.');}finally{this.busy.set(false);}}
  private async loadConnected(local:boolean){
    const view=await this.useCases.load(local,this.page()==='details'?this.businessId():null);
    this.data.set(view.data);
    if(view.details){
      this.workSchedule.set(view.details.schedule);this.detailServices.set(view.details.services);
      if(view.details.preferences){this.preferences.set(view.details.preferences);this.preferenceDraft.set(view.details.preferences);}
    }
  }
  async toggleSaved(b:Business){
    if(this.local()||this.busy()||!this.ready())return;
    this.busy.set(true);this.error.set('');
    const saved=!b.isSaved;
    try{await this.api.setSaved(b.id,saved);
      this.data.update(d=>({...d,businesses:d.businesses.map(x=>x.id===b.id?{...x,isSaved:saved}:x)}));
    }catch{this.error.set('ذخیره نشان کسب‌وکار ناموفق بود.');}
    finally{this.busy.set(false);}
  }
  async toggle(b:Business){if(!this.local()||this.busy()||!this.ready())return;this.busy.set(true);this.error.set('');try{await this.api.setReminder(true,b.id,!b.enabled);this.data.update(d=>({...d,businesses:d.businesses.map(x=>x.id===b.id?{...x,enabled:!b.enabled}:x)}));}catch{this.error.set('ذخیره وضعیت ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}}
}
