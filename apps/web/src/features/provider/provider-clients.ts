import {recurrenceUnit,recurrenceClock,type RecurrenceUnit} from '../recurrence/domain/service-recurrence';
import {PersianTimePicker} from '../shared/persian-time-picker';
import {minuteTime,tehranClock,timeMinutes} from '../shared/domain/persian-time-model';
import { WorkspaceApi, type NamedRow, type ServiceRow, type FieldDefinition, type VisitRow, toServiceVisit } from '../live/workspace-api';
import { OperationsApi, OperationBusiness } from '../live/operations-api';
import type { Client } from './domain/provider-client-model';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { canonicalMobile, validVisitDates, type ServiceVisit } from './domain/provider-client-model';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { validateField, type DynamicField, type FieldSnapshot } from '../catalog/domain/preview-catalog-model';
import { isoDay, parseDay, jalaliFormat } from '../shared/domain/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';

type ProductionId=number|string;
type ProviderClient=Omit<Client,'id'>&{id:ProductionId};
type ProviderField=Omit<DynamicField,'id'>&{id:ProductionId};
type ProviderSnapshot=ProviderField&{value:string};
type ProviderVisit=Omit<ServiceVisit,'id'|'clientId'|'customFields'>&{id:ProductionId;clientId:ProductionId;customFields:ProviderSnapshot[]};
type Named={id:ProductionId;name:string};
type CatalogService=Named&{categoryId:ProductionId;intervalDays:number;recurrenceUnit?:RecurrenceUnit};
type CatalogField=ProviderField&{categoryId:ProductionId;serviceId?:ProductionId};
interface ActualVisit {id:string;clientId:string;serviceId:string;categoryId:string;service:string;date:string;nextDate:string;note:string;customFields:ProviderSnapshot[];recurrenceUnit?:RecurrenceUnit|null;recurrenceCount?:number|null;visitedAtUtc?:string|null;baseDueAtUtc?:string|null;providerDueAtUtc?:string|null}
@Component({selector:'pertime-provider-clients',imports:[ReactiveFormsModule,JalaliPicker,PersianTimePicker],templateUrl:'./provider-clients.html'})
export class ProviderClientsPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly query=signal('');
  readonly notice=signal('');
  readonly catalogCategories=signal<Named[]>([]);
  readonly catalogFields=signal<CatalogField[]>([]);
  readonly catalogServices=signal<CatalogService[]>([]);
  readonly businesses=signal<Named[]>([]);
  readonly businessId=signal<ProductionId|null>(null);
  readonly busy=signal(false);
  readonly ready=signal(false);
  private readonly api=inject(WorkspaceApi);private readonly operations=inject(OperationsApi);private readonly router=inject(Router);readonly local=signal(true);readonly localAcceptance=signal(false);private visitRequestId:string|null=null;
  constructor(){void this.initialize();}
  async initialize(){
    try{
      const status=await this.api.status();this.local.set(status.workspace===true);this.localAcceptance.set(status.localAcceptance===true);
      this.businesses.set(this.local()?await this.api.get<NamedRow[]>('/businesses'):await this.operations.list<OperationBusiness>('/provider/businesses'));
      const query=this.route.snapshot.queryParamMap.get('businessId');
      const selected=this.local()?(Number(query)||this.api.selectedBusinessId):(query||this.operations.selectedBusinessId);
      if(selected!==null&&this.businesses().some(b=>b.id===selected))await this.selectBusiness(selected);
      else if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);
    }catch{this.providerError.set('دریافت کسب‌وکار ناموفق بود.');}
  }
  async selectBusiness(value:ProductionId){
    const id=this.local()?Number(value):String(value);
    if(this.busy())return;this.busy.set(true);this.ready.set(false);this.businessId.set(id);
    if(typeof id==='number')this.api.selectedBusinessId=id;else this.operations.selectedBusinessId=id;
    this.clients.set([]);this.clientVisits.set([]);this.clientId.set(null);this.visitClient.reset();this.providerEditId.set(null);this.visitRequestId=null;
    try{
      if(this.local()){
        const base='/businesses/'+id;
        const [clients,visits,services,categories,fields,serviceFields]=await Promise.all([this.api.get<Client[]>(base+'/customer-records'),this.api.get<VisitRow[]>(base+'/customer-visits'),this.api.get<ServiceRow[]>(base+'/services'),this.api.get<NamedRow[]>('/categories'),this.api.get<FieldDefinition[]>('/fields'),this.api.get<CatalogField[]>(base+'/service-visit-fields')]);
        this.clients.set(clients.map(c=>({...c,confirmed:this.localAcceptance()})));this.clientVisits.set(visits.map(toServiceVisit));this.catalogFields.set([...fields.filter(f=>services.some(s=>s.categoryId===f.categoryId)),...serviceFields]);this.catalogServices.set(services);this.catalogCategories.set(categories.filter(c=>services.some(s=>s.categoryId===c.id)||visits.some(v=>v.categoryId===c.id)));
      }else{
        const base='/provider/businesses/'+encodeURIComponent(String(id));
        const [clients,visits,services,categories,serviceFields]=await Promise.all([this.operations.list<{id:string;displayName:string;mobile:string}>(base+'/customers'),this.operations.list<ActualVisit>(base+'/customer-visits'),this.operations.get<CatalogService[]>(base+'/services'),this.operations.get<Named[]>('/provider/categories'),this.operations.get<CatalogField[]>(base+'/service-visit-fields')]);
        const fields=await Promise.all([...new Set(services.map(s=>s.categoryId))].map(category=>this.operations.get<CatalogField[]>('/provider/categories/'+category+'/fields')));
        this.clients.set(clients.map(c=>({id:c.id,name:c.displayName,mobile:c.mobile,confirmed:true})));this.clientVisits.set(visits);this.catalogFields.set([...fields.flat(),...serviceFields]);this.catalogServices.set(services);this.catalogCategories.set(categories.filter(c=>services.some(s=>s.categoryId===c.id)||visits.some(v=>v.categoryId===c.id)));
      }
      this.chooseVisitService('');this.ready.set(true);this.providerError.set('');
      const param=this.route.snapshot.queryParamMap.get('clientId');const requested=this.local()?Number(param):param;
      if(requested!==null&&this.clients().some(c=>c.id===requested)){if(this.key==='clients')this.openClient(requested);if(this.key==='visit')this.startProviderVisit(requested);}
    }catch{this.providerError.set('دریافت اطلاعات ناموفق بود.');}finally{this.busy.set(false);}
  }
  private base(){return '/businesses/'+this.businessId();}
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly providerPanel=signal<'list'|'add'|'confirm'|'detail'|'visit'|'history'>(this.key==='visit'?'visit':this.key==='history'?'history':'list');
  readonly clients=signal<ProviderClient[]>([]);
  readonly clientVisits=signal<ProviderVisit[]>([]);
  readonly clientId=signal<ProductionId|null>(null);
  readonly activeClient=computed(()=>this.clients().find(c=>c.id===this.clientId()));
  readonly shownClients=computed(()=>this.clients().filter(c=>`${c.name} ${c.mobile}`.includes(this.query().trim())));
  readonly shownClientVisits=computed(()=>this.clientVisits().filter(v=>this.clientId()===null||v.clientId===this.clientId()).slice().sort((a,b)=>b.date.localeCompare(a.date)));
  readonly clientName=new FormControl('',{nonNullable:true});
  readonly clientMobile=new FormControl('',{nonNullable:true});
  readonly consent=new FormControl(false,{nonNullable:true});
  readonly visitClient=new FormControl<ProductionId|null>(null);
  readonly visitCategory=signal('');
  readonly visitService=new FormControl('',{nonNullable:true});
  readonly visitServiceName=signal('');
  readonly visitServiceOptions=computed(()=>this.catalogServices().map(row=>({id:row.id,values:{name:row.name}})));
  readonly dynamicFields=signal<(ProviderField & {control:FormControl<string>})[]>([]);
  private makeFields(definitions:ProviderField[],snapshots:ProviderSnapshot[]=[]){return definitions.map(f=>({...f,control:new FormControl(snapshots.find(x=>x.id===f.id)?.value??'',{nonNullable:true})}));}
  readonly visitIntervalUnit=signal<RecurrenceUnit>('day');
  readonly visitTime=new FormControl('',{nonNullable:true});
  readonly recurrenceClock=recurrenceClock;
  chooseVisitService(id:string){const service=this.catalogServices().find(s=>String(s.id)===id);this.visitService.setValue(service?String(service.id):'');this.visitIntervalUnit.set(recurrenceUnit(service?.recurrenceUnit));this.visitTime.reset();const category=service?String(service.categoryId):'';this.visitCategory.set(category);this.dynamicFields.set(this.makeFields(this.catalogFields().filter(f=>String(f.categoryId)===category&&(f.serviceId===undefined||String(f.serviceId)===id))));}
  readonly visitCategoryName=computed(()=> this.catalogCategories().find(row=>String(row.id)===this.visitCategory())?.name??'دسته‌بندی');
  readonly serviceDate=new FormControl(this.localDate(new Date()),{nonNullable:true});
  readonly nextDate=new FormControl('',{nonNullable:true});
  readonly serviceNote=new FormControl('',{nonNullable:true});
  readonly providerEditId=signal<ProductionId|null>(null);
  readonly providerError=signal('');
  followingDay(value:string){const d=parseDay(value);if(!d)return '';d.setDate(d.getDate()+1);return isoDay(d);}
  localDate(d:Date){return tehranClock(d).date;}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=parseDay(value);return d?this.formatDate(d):'تاریخ نامعتبر';}
  openProviderPanel(panel:'list'|'add'|'confirm'|'detail'|'visit'|'history'){this.providerError.set('');this.notice.set('');this.providerPanel.set(panel);}
  startAddClient(){if(!this.local()||this.localAcceptance()){void this.router.navigate(['/provider/relationships'],{queryParams:{businessId:this.businessId()}});return;}this.clientName.reset();this.clientMobile.reset();this.consent.reset();this.openProviderPanel('add');}
  prepareClient(){const mobile=canonicalMobile(this.clientMobile.value);if(!mobile||!this.clientName.value.trim()){this.providerError.set('نام و شماره موبایل معتبر وارد کنید.');return;}if(this.clients().some(c=>c.mobile===mobile)){this.providerError.set('این شماره در فهرست مشتریان موجود است.');return;}this.openProviderPanel('confirm');}
  async confirmClient(){const mobile=canonicalMobile(this.clientMobile.value);const name=this.clientName.value.trim();if(!mobile||!name||!this.consent.value||!this.ready()||this.busy())return;this.busy.set(true);try{const result=await this.api.post(this.base()+'/customer-records',{name,mobile}) as {id:number};this.clients.update(c=>[...c,{id:result.id,name,mobile,confirmed:false}]);this.openClient(result.id);this.notice.set('مشتری ذخیره شد.');}catch{this.providerError.set('ذخیره مشتری ناموفق بود؛ شماره تکراری یا خطای ارتباط.');}finally{this.busy.set(false);}}

  openClient(id:ProductionId){if(!this.clients().some(c=>c.id===id))return;this.clientId.set(id);this.openProviderPanel('detail');}
  clientLabel(id:ProductionId){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
  openHistory(){this.clientId.set(null);this.openProviderPanel('history');}
  startProviderVisit(id:ProductionId|null=null){this.visitRequestId=null;this.providerEditId.set(null);this.visitClient.setValue(id);this.chooseVisitService('');this.visitServiceName.set('');this.serviceDate.setValue(this.localDate(new Date()));this.nextDate.reset();this.serviceNote.reset();this.openProviderPanel('visit');}
  editProviderVisit(v:ProviderVisit){this.providerEditId.set(v.id);this.visitClient.setValue(v.clientId);this.visitCategory.set(v.categoryId);this.visitService.setValue(v.serviceId);this.visitServiceName.set(v.service);this.dynamicFields.set(this.makeFields(v.customFields,v.customFields));this.serviceDate.setValue(v.date);this.visitIntervalUnit.set(recurrenceUnit(v.recurrenceUnit));this.visitTime.setValue(v.visitedAtUtc?minuteTime(tehranClock(new Date(v.visitedAtUtc)).minute):'');this.nextDate.setValue(v.nextDate===v.date||v.baseDueAtUtc&&v.baseDueAtUtc===v.providerDueAtUtc?'':v.nextDate);this.serviceNote.setValue(v.note);this.openProviderPanel('visit');}
  async saveProviderVisit(){
    if(!this.ready()||this.busy())return;
    const clientId=this.visitClient.value;
    const previous=this.clientVisits().find(v=>v.id===this.providerEditId());
    const serviceId=previous?.serviceId??this.visitService.value;
    const service=previous?.service??this.visitServiceOptions().find(row=>String(row.id)===serviceId)?.values['name'];
    const date=this.serviceDate.value,nextDate=this.nextDate.value;
    if(clientId===null||!this.clients().some(c=>c.id===clientId)||!service){this.providerError.set('مشتری و نوع خدمت را مشخص کنید.');return;}
    if(!validVisitDates(date,nextDate,this.localDate(new Date()))){this.providerError.set('تاریخ مراجعه یا تاریخ مراجعه بعدی معتبر نیست.');return;}
    if(this.visitIntervalUnit()==='hour'&&timeMinutes(this.visitTime.value)<0){this.providerError.set('ساعت واقعی مراجعه را برای تناوب ساعتی مشخص کنید.');return;}
    const fields:{id:ProductionId;value:string}[]=[];
    for(const field of this.dynamicFields()) {const checked=validateField(field,field.control.value);if(!checked.valid||checked.value.length>200){this.providerError.set('مقدار فیلد «'+field.label+'» معتبر نیست.');return;}fields.push({id:field.id,value:checked.value});}
    this.busy.set(true);
    try{
      const payload={id:previous?.id??null,clientId,serviceId:this.local()?Number(serviceId):serviceId,date,visitTime:this.visitIntervalUnit()==='hour'?this.visitTime.value+':00':null,nextDate:nextDate||null,note:this.serviceNote.value.trim(),fields};
      if(this.local())await this.api.post(this.base()+'/customer-visits',payload);
      else{if(!previous&&!this.visitRequestId)this.visitRequestId=crypto.randomUUID();await this.operations.post('/provider'+this.base()+'/customer-visits',{...payload,requestId:this.visitRequestId});this.visitRequestId=null;}
    }catch{this.providerError.set('ذخیره مراجعه ناموفق بود.');return;}finally{this.busy.set(false);}
    await this.selectBusiness(this.businessId()!);if(this.ready()){this.openClient(clientId);this.notice.set('مراجعه ذخیره شد.');}
  }

  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly todayIso=this.localDate(new Date());
}
