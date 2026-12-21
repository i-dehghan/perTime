import { DemoCatalogApi, type NamedRow, type VisitRow, toServiceVisit } from '../live/demo-catalog-api';
import type { Client, ServiceVisit } from '../design-preview/provider-client-model';
import { DemoBookingPanel } from '../shared/demo-booking-panel';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { isoDay, parseDay, jalaliFormat } from '../design-preview/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';
import { ledger, bookingRequests } from '../design-preview/preview-state';

@Component({selector:'pertime-provider-operations',imports:[RouterLink,ReactiveFormsModule,DemoBookingPanel],templateUrl:'./provider-operations.html'})
export class ProviderOperationsPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly query=signal('');
  readonly notice=signal('');
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly upcomingVisits=computed(()=>this.clientVisits().filter(v=>v.nextDate>=this.todayIso).slice().sort((a,b)=>a.nextDate.localeCompare(b.nextDate)));
  readonly dashboardClients=computed(()=>this.clients().filter(c=>`${c.name} ${c.mobile}`.includes(this.query().trim())));
  readonly pendingBookings=signal(0);
  readonly clients=signal<Client[]>([]);
  readonly clientVisits=signal<ServiceVisit[]>([]);
  readonly businesses=signal<NamedRow[]>([]);
  readonly businessId=signal<number|null>(null);
  readonly busy=signal(false);
  readonly ready=signal(false);
  readonly dashboardError=signal('');
  private readonly api=inject(DemoCatalogApi);
  readonly recentVisits=computed(()=>this.clientVisits().slice().sort((a,b)=>b.date.localeCompare(a.date)||b.id-a.id).slice(0,5));
  readonly requestMode=signal<'loading'|'demo'|'preview'|'error'>('loading');
  async detectRequests(){try{const status=await this.api.status();this.requestMode.set(status.demo?'demo':'preview');}catch(e){this.requestMode.set(e instanceof HttpErrorResponse&&e.status===404?'preview':'error');}}
  constructor(){if(this.screen.kind==='dashboard')void this.initializeDashboard();if(this.screen.kind==='provider-requests')void this.detectRequests();}
  async initializeDashboard(){if(this.busy())return;this.busy.set(true);this.dashboardError.set('');this.ready.set(false);this.clients.set([]);this.clientVisits.set([]);try{const businesses=await this.api.get<NamedRow[]>('/businesses');this.businesses.set(businesses);const selected=this.businessId()??(Number(this.route.snapshot.queryParamMap.get('businessId'))||this.api.selectedBusinessId);this.businessId.set(businesses.some(b=>b.id===selected)?selected:businesses.length===1?businesses[0].id:null);}catch{this.dashboardError.set('دریافت کسب‌وکارها ناموفق بود.');}finally{this.busy.set(false);}const id=this.businessId();if(id!==null&&!this.dashboardError())await this.loadDashboard(id);}
  async loadDashboard(id:number){if(this.busy()||!this.businesses().some(b=>b.id===id))return;this.businessId.set(id);this.api.selectedBusinessId=id;this.busy.set(true);this.ready.set(false);this.dashboardError.set('');this.clients.set([]);this.clientVisits.set([]);try{const base='/businesses/'+id;const [clients,visits,bookings]=await Promise.all([this.api.get<Client[]>(base+'/customer-records'),this.api.get<VisitRow[]>(base+'/customer-visits'),this.api.get<{status:string}[]>(base+'/bookings')]);this.pendingBookings.set(bookings.filter(b=>b.status==='pending').length);this.clients.set(clients);this.clientVisits.set(visits.map(toServiceVisit));this.ready.set(true);}catch{this.dashboardError.set('دریافت اطلاعات داشبورد ناموفق بود.');}finally{this.busy.set(false);}}

  readonly clientId=signal<number|null>(null);
  readonly nextDate=new FormControl('',{nonNullable:true});
  localDate(d:Date){return isoDay(d);}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=parseDay(value);return d?this.formatDate(d):'تاریخ نامعتبر';}
  clientLabel(id:number){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly todayIso=this.localDate(new Date());
  readonly ledger=ledger;
  readonly balance=computed(()=>this.ledger().reduce((sum,t)=>sum+t.amount,0));
  readonly transactionId=signal<number|null>(null);
  readonly ledgerFilter=signal('all');
  readonly shownLedger=computed(()=>this.ledger().filter(t=>this.ledgerFilter()==='all'||t.kind===this.ledgerFilter()));
  readonly money=(n:number)=>new Intl.NumberFormat('fa-IR').format(n);
  readonly charge=new FormControl('',{nonNullable:true});
  readonly chargeError=signal('');
  addCredit(){const raw=this.charge.value.trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d>='۰'?0x6f0:0x660)));const amount=Number(raw);if(!/^\d+$/.test(raw)||!Number.isSafeInteger(amount)||amount<=0||!Number.isSafeInteger(this.balance()+amount)){this.chargeError.set('مبلغ صحیح و مثبت وارد کنید.');return;}this.ledger.update(items=>[{id:(items[0]?.id??0)+1,amount,date:new Date(),kind:'credit'},...items]);this.charge.reset();this.chargeError.set('');this.notice.set('افزایش اعتبار آزمایشی ثبت شد؛ هیچ پرداخت واقعی انجام نشد.');}
  readonly bookingRequests=bookingRequests;
  readonly bookingFilter=signal('pending');
  readonly requestStates=[{key:'pending',label:'در انتظار'},{key:'accepted',label:'تأیید شده'},{key:'rejected',label:'رد شده'}];
  readonly shownBookings=computed(()=>this.bookingRequests().filter(x=>x.state===this.bookingFilter()));
  resolveRequest(id:number,state:'accepted'|'rejected'){this.bookingRequests.update(items=>items.map(x=>x.id===id&&x.state==='pending'?{...x,state}:x));this.notice.set('وضعیت درخواست آزمایشی تغییر کرد.');}
}
