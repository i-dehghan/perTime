import {recurrenceClock,isRecurrenceUpcoming} from '../recurrence/domain/service-recurrence';
import { WeeklyDueRing } from '../shared/weekly-due-ring';
import { isInCurrentWeek } from '../customer/domain/business-directory-model';
import { OperationsApi, OperationBusiness } from '../live/operations-api';
import { IdentityApi } from '../access/identity-api';
import { WorkspaceApi, type NamedRow, type VisitRow, toServiceVisit } from '../live/workspace-api';
import type { Client, ServiceVisit } from './domain/provider-client-model';
import { BookingPanel } from '../bookings/ui/booking-panel';
import { RoleGuide } from '../shared/role-guide';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { isoDay, parseDay, jalaliFormat } from '../shared/domain/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';
import { ledger, bookingRequests } from '../design-preview/preview-state';

type DashboardId=number|string;
type DashboardClient=Omit<Client,'id'>&{id:DashboardId};
type DashboardVisit=Omit<ServiceVisit,'id'|'clientId'|'customFields'>&{id:DashboardId;clientId:DashboardId;customFields:{id:DashboardId;label:string;value:string}[]};
interface ProviderOperationVisit {id:string;clientId:string;service:string;date:string;nextDate:string;providerDueAtUtc?:string|null;note:string;categoryId:string;serviceId:string;customFields:{id:DashboardId;label:string;value:string}[]}
interface ProviderDue {visitId:string;relationshipId:string;serviceId:string;serviceName:string;visitedOn:string;effectiveDue:string;effectiveDueAtUtc?:string|null}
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
  private readonly api=inject(WorkspaceApi);
  private readonly operations=inject(OperationsApi);
  private readonly identity=inject(IdentityApi);
  readonly recentVisits=computed(()=>this.clientVisits().slice().sort((a,b)=>b.date.localeCompare(a.date)||String(b.id).localeCompare(String(a.id))).slice(0,5));
  readonly requestMode=signal<'loading'|'demo'|'preview'|'error'>('loading');
  async detectRequests(){try{const status=await this.api.status();this.requestMode.set(status.workspace||status.ready?'demo':'error');}catch(e){this.requestMode.set('error');}}
  constructor(){if(this.screen.kind==='dashboard')void this.initializeDashboard();if(this.screen.kind==='provider-requests')void this.detectRequests();}
  async initializeDashboard(){
    if(this.busy())return;
    this.busy.set(true);this.dashboardError.set('');this.ready.set(false);this.clients.set([]);this.clientVisits.set([]);this.productionDue.set([]);
    try{
      const status=await this.api.status();this.local.set(status.workspace===true);
      if(!this.local()&&(await this.identity.me()).role!=='provider')throw new Error('Wrong role');
      const businesses=this.local()?await this.api.get<NamedRow[]>('/businesses'):await this.operations.list<OperationBusiness>('/provider/businesses');
      this.businesses.set(businesses);
      const query=this.route.snapshot.queryParamMap.get('businessId');
      const selected=this.businessId()??(this.local()?(Number(query)||this.api.selectedBusinessId):(query||this.operations.selectedBusinessId));
      this.businessId.set(businesses.some(b=>b.id===selected)?selected:businesses.length===1?businesses[0].id:null);
    }catch{this.dashboardError.set('دریافت کسب‌وکارها ناموفق بود.');}finally{this.busy.set(false);}
    const id=this.businessId();if(id!==null&&!this.dashboardError())await this.loadDashboard(id);
  }
  async loadDashboard(value:DashboardId){
    const id=this.local()?Number(value):String(value);
    if(this.busy()||!this.businesses().some(b=>b.id===id))return;
    this.businessId.set(id);if(typeof id==='number')this.api.selectedBusinessId=id;else this.operations.selectedBusinessId=id;
    this.busy.set(true);this.ready.set(false);this.dashboardError.set('');this.clients.set([]);this.clientVisits.set([]);this.productionDue.set([]);
    try{
      if(this.local()){
        const base='/businesses/'+id;
        const [clients,visits,bookings]=await Promise.all([this.api.get<Client[]>(base+'/customer-records'),this.api.get<VisitRow[]>(base+'/customer-visits'),this.api.get<{status:string}[]>(base+'/bookings')]);
        this.pendingBookings.set(bookings.filter(b=>b.status==='pending').length);this.clients.set(clients);this.clientVisits.set(visits.map(toServiceVisit));
      }else{
        const base='/provider/businesses/'+encodeURIComponent(String(id));
        const [clients,visits,bookings,due]=await Promise.all([this.operations.list<{id:string;displayName:string;mobile:string}>(base+'/customers'),this.operations.list<ProviderOperationVisit>(base+'/customer-visits'),this.operations.list<{status:string}>(base+'/bookings'),this.operations.list<ProviderDue>(base+'/recurring')]);
        this.clients.set(clients.map(c=>({id:c.id,name:c.displayName,mobile:c.mobile,confirmed:true})));
        this.clientVisits.set(visits);
        this.productionDue.set(due.map(v=>({id:v.visitId,clientId:v.relationshipId,service:v.serviceName,date:v.visitedOn,nextDate:v.effectiveDue,providerDueAtUtc:v.effectiveDueAtUtc,categoryId:'',serviceId:v.serviceId,customFields:[],note:''})));
        this.pendingBookings.set(bookings.filter(b=>b.status==='pending').length);
      }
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
