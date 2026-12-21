import { Component, computed, inject, input, signal } from '@angular/core';
import { DemoBookingPanel } from '../shared/demo-booking-panel';
import { FormControl } from '@angular/forms';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { DemoCatalogApi } from '../live/demo-catalog-api';
import { isInCurrentWeek } from './business-directory-model';
import { jalaliFormat, parseDay, isoDay } from '../design-preview/jalali-date';

interface Business { id:number; name:string; categoryId:number; categoryName:string; city:string; address:string; enabled:boolean; weekdays:number }
interface History { id:number; businessId:number; serviceId:number; service:string; date:string; baseDue:string; nextDate:string; suggestedDue:string; customerOverride:string|null; effectiveDue:string; customFields:{id:number;label:string;value:string}[] }
interface CustomerData { businesses:Business[]; visits:History[] }

// Keep the static design preview separate from the connected demo.
export class CustomerConnection {
  readonly mode=signal<'loading'|'preview'|'connected'|'error'>('loading');
  private readonly api=inject(DemoCatalogApi);
  constructor(){void this.detect();}
  async detect(){this.mode.set('loading');try{const status=await this.api.status();this.mode.set(status.demo?'connected':'preview');}catch(error){this.mode.set(error instanceof HttpErrorResponse&&error.status===404?'preview':'error');}}
}

@Component({selector:'pertime-customer-connected',imports:[RouterLink,JalaliPicker,DemoBookingPanel],templateUrl:'./customer-connected.html',styleUrls:['./customer-home.scss','./customer-connected.scss']})
export class CustomerConnected {
  readonly page=input.required<string>();
  readonly businessId=input<string|null>(null);
  private readonly api=inject(DemoCatalogApi);
  readonly data=signal<CustomerData>({businesses:[],visits:[]});
  readonly busy=signal(false);
  readonly error=signal('');
  readonly ready=signal(false);
  readonly query=signal('');
  readonly category=signal('');
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly business=computed(()=>this.data().businesses.find(b=>String(b.id)===this.businessId()));
  readonly categories=computed(()=>[...new Map(this.data().businesses.map(b=>[b.categoryId,b.categoryName||'بدون دسته‌بندی'])).entries()]);
  readonly visible=computed(()=>this.data().businesses.filter(b=>(!this.category()||String(b.categoryId)===this.category())&&`${b.name} ${b.categoryName}`.includes(this.query().trim())));
  readonly history=computed(()=>this.data().visits.filter(v=>v.businessId===this.business()?.id));
  readonly upcoming=computed(()=>this.data().visits.filter(v=>v.effectiveDue>=isoDay(new Date())&&this.data().businesses.some(b=>b.id===v.businessId&&b.enabled)).slice().sort((a,b)=>a.effectiveDue.localeCompare(b.effectiveDue)));
  readonly todayOnly=signal(false);
  readonly week=computed(()=>this.upcoming().filter(v=>{const d=parseDay(v.effectiveDue);return !!d&&isInCurrentWeek(d,new Date());}));
  readonly weekServices=computed(()=>[...new Set(this.week().map(v=>v.service))]);
  readonly shownDue=computed(()=>this.upcoming().filter(v=>(!this.todayOnly()||v.effectiveDue===isoDay(new Date()))&&`${this.name(v.businessId)} ${v.service}`.includes(this.query().trim())));
  readonly weekdays=[{label:'شنبه',bit:6},{label:'یکشنبه',bit:0},{label:'دوشنبه',bit:1},{label:'سه‌شنبه',bit:2},{label:'چهارشنبه',bit:3},{label:'پنجشنبه',bit:4},{label:'جمعه',bit:5}];
  readonly editing=signal<number|null>(null);
  readonly overrideDate=new FormControl('',{nonNullable:true});
  minDate(v:History){const next=parseDay(v.date);if(next)next.setDate(next.getDate()+1);return [isoDay(new Date()),next?isoDay(next):''].sort().at(-1)??'';}
  edit(v:History){this.editing.set(v.id);this.overrideDate.setValue(v.customerOverride??v.effectiveDue);}
  isPreferred(b:Business,bit:number){return (b.weekdays & (1<<bit))!==0;}
  async setWeekday(b:Business,bit:number){await this.save('/customer/businesses/'+b.id+'/weekdays',{weekdays:b.weekdays^(1<<bit)});}
  async saveDue(v:History,reset=false){const value=reset?null:this.overrideDate.value;if(!reset&&(!value||value<this.minDate(v)))return;await this.save('/customer/visits/'+v.id+'/due-date',{overrideDate:value});}
  private async save(path:string,body:object){if(this.busy()||!this.ready())return;this.busy.set(true);this.error.set('');try{await this.api.post(path,body);this.data.set(await this.api.get<CustomerData>('/customer/businesses'));this.editing.set(null);}catch{this.error.set('ذخیره موعد یا روز ترجیحی ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}}
  constructor(){void this.reload();}
  date(value:string){const day=parseDay(value);return day?jalaliFormat.format(day):'—';}
  name(id:number){return this.data().businesses.find(b=>b.id===id)?.name??'—';}
  async reload(){if(this.busy())return;this.busy.set(true);this.error.set('');this.ready.set(false);this.data.set({businesses:[],visits:[]});try{this.data.set(await this.api.get<CustomerData>('/customer/businesses'));this.ready.set(true);}catch{this.error.set('دریافت اطلاعات ناموفق بود. ورود با نقش مشتری را بررسی کنید.');}finally{this.busy.set(false);}}
  async toggle(b:Business){if(this.busy()||!this.ready())return;this.busy.set(true);this.error.set('');try{await this.api.post('/customer/businesses/'+b.id+'/enabled',{enabled:!b.enabled});this.data.update(d=>({...d,businesses:d.businesses.map(x=>x.id===b.id?{...x,enabled:!b.enabled}:x)}));}catch{this.error.set('ذخیره وضعیت ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}}
}
