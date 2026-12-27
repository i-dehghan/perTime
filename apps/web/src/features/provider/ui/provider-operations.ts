import {recurrenceClock,isRecurrenceUpcoming} from '../../recurrence/domain/service-recurrence';
import { WeeklyDueRing } from '../../shared/weekly-due-ring';
import { isInCurrentWeek } from '../../customer/domain/business-directory-model';
import { PROVIDER_PORT } from '../infrastructure/http-provider-port';
import { ProviderUseCases } from '../application/provider-use-cases';
import type { ProviderId as DashboardId,ProviderClient as DashboardClient,DashboardVisit } from '../domain/provider-records';
import { BookingPanel } from '../../bookings/ui/booking-panel';
import { RoleGuide } from '../../shared/ui/role-guide';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { isoDay, parseDay, jalaliFormat } from '../../shared/domain/jalali-date';
import { customer, provider } from '../../design-preview/preview-screens';
import { ledger, bookingRequests } from '../../design-preview/preview-state';

@Component({selector:'pertime-provider-operations',imports:[RouterLink,ReactiveFormsModule,BookingPanel,WeeklyDueRing,RoleGuide],templateUrl:'./provider-operations.html'})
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
  readonly recurrenceClock=recurrenceClock;
  readonly upcomingVisits=computed(()=>(this.local()?this.clientVisits():this.productionDue()).filter(v=>isRecurrenceUpcoming(v.nextDate,v.providerDueAtUtc,new Date())).slice().sort((a,b)=>(a.providerDueAtUtc??a.nextDate).localeCompare(b.providerDueAtUtc??b.nextDate)));
  readonly todayOnly=signal(false);
  readonly weekVisits=computed(()=>this.upcomingVisits().filter(v=>{const day=parseDay(v.nextDate);return !!day&&isInCurrentWeek(day,new Date());}));
  readonly weekCustomers=computed(()=>new Set(this.weekVisits().map(v=>v.clientId)).size);
  readonly shownUpcoming=computed(()=>this.upcomingVisits().filter(v=>!this.todayOnly()||v.nextDate===this.todayIso));
  readonly dashboardClients=computed(()=>this.clients().filter(c=>(!this.todayOnly()||this.shownUpcoming().some(v=>v.clientId===c.id))&&`${c.name} ${c.mobile}`.includes(this.query().trim())));
  readonly serviceCounts=computed(()=>{const counts=new Map<string,number>();for(const v of this.weekVisits())counts.set(v.service,(counts.get(v.service)??0)+1);return [...counts].sort((a,b)=>b[1]-a[1]);});
  readonly showClientFilters=signal(false);
  clientUpcoming(id:DashboardId){return this.upcomingVisits().filter(v=>v.clientId===id);}
  clientServices(id:DashboardId){const list=this.clientUpcoming(id);return [...new Set((list.length?list:this.clientVisits().filter(v=>v.clientId===id)).map(v=>v.service))].slice(0,3);}

  readonly pendingBookings=signal(0);
  readonly clients=signal<DashboardClient[]>([]);
  readonly clientVisits=signal<DashboardVisit[]>([]);
  readonly productionDue=signal<DashboardVisit[]>([]);
  readonly local=signal(true);
  readonly businesses=signal<{id:DashboardId;name:string}[]>([]);
  readonly businessId=signal<DashboardId|null>(null);
  readonly busy=signal(false);
  readonly ready=signal(false);
  readonly dashboardError=signal('');
  private readonly port=inject(PROVIDER_PORT);
  private readonly useCases=new ProviderUseCases(this.port);
  readonly recentVisits=computed(()=>this.clientVisits().slice().sort((a,b)=>b.date.localeCompare(a.date)||String(b.id).localeCompare(String(a.id))).slice(0,5));
  readonly requestMode=signal<'loading'|'demo'|'preview'|'error'>('loading');
  async detectRequests(){try{const status=await this.port.status();this.requestMode.set(status.workspace||status.ready?'demo':'error');}catch(e){this.requestMode.set('error');}}
  constructor(){if(this.screen.kind==='dashboard')void this.initializeDashboard();if(this.screen.kind==='provider-requests')void this.detectRequests();}
  async initializeDashboard(){
    if(this.busy())return;
    this.busy.set(true);this.dashboardError.set('');this.ready.set(false);this.clients.set([]);this.clientVisits.set([]);this.productionDue.set([]);
    try{
      const view=await this.useCases.open(this.route.snapshot.queryParamMap.get('businessId'),this.businessId(),true);
      this.local.set(view.local);this.businesses.set(view.businesses);this.businessId.set(view.selected);
    }catch{this.dashboardError.set('دریافت کسب‌وکارها ناموفق بود.');}finally{this.busy.set(false);}
    const id=this.businessId();if(id!==null&&!this.dashboardError())await this.loadDashboard(id);
  }
  async loadDashboard(value:DashboardId){
    const id=this.local()?Number(value):String(value);
    if(this.busy()||!this.businesses().some(b=>b.id===id))return;
    this.businessId.set(id);this.port.rememberBusiness(id);
    this.busy.set(true);this.ready.set(false);this.dashboardError.set('');this.clients.set([]);this.clientVisits.set([]);this.productionDue.set([]);
    try{
      const view=await this.port.dashboard(this.local(),id);
      this.clients.set(view.clients);this.clientVisits.set(view.visits);this.productionDue.set(view.due);this.pendingBookings.set(view.pendingBookings);
      this.ready.set(true);
    }catch{this.dashboardError.set('دریافت اطلاعات داشبورد ناموفق بود.');}finally{this.busy.set(false);}
  }


  readonly clientId=signal<number|null>(null);
  readonly nextDate=new FormControl('',{nonNullable:true});
  localDate(d:Date){return isoDay(d);}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=parseDay(value);return d?this.formatDate(d):'تاریخ نامعتبر';}
  clientLabel(id:DashboardId){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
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
