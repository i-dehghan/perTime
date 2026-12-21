import { DemoCatalogApi, type NamedRow, type ServiceRow, type FieldDefinition, type VisitRow, toServiceVisit } from '../live/demo-catalog-api';
import type { Client } from '../design-preview/provider-client-model';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { canonicalMobile, validVisitDates, type ServiceVisit } from '../design-preview/provider-client-model';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { validateField, type DynamicField, type FieldSnapshot } from '../shared/preview-catalog-model';
import { isoDay, parseDay, jalaliFormat } from '../design-preview/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';
import { businessCategory, businessServices } from '../design-preview/preview-state';

@Component({selector:'pertime-provider-clients',imports:[ReactiveFormsModule,JalaliPicker],templateUrl:'./provider-clients.html'})
export class ProviderClientsPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly query=signal('');
  readonly notice=signal('');
  readonly categories=computed(()=>this.catalogCategories().map(c=>({id:c.id,values:{name:c.name}})));
  readonly catalogCategories=signal<NamedRow[]>([]);
  readonly catalogFields=signal<FieldDefinition[]>([]);
  readonly catalogServices=signal<ServiceRow[]>([]);
  readonly businesses=signal<NamedRow[]>([]);
  readonly businessId=signal<number|null>(null);
  readonly busy=signal(false);
  readonly ready=signal(false);
  private readonly api=inject(DemoCatalogApi);
  constructor(){void this.initialize();}
  async initialize(){try{this.businesses.set(await this.api.get<NamedRow[]>('/businesses'));const selected=Number(this.route.snapshot.queryParamMap.get('businessId'))||this.api.selectedBusinessId;if(selected!==null&&this.businesses().some(b=>b.id===selected))await this.selectBusiness(selected);else if(this.businesses().length===1)await this.selectBusiness(this.businesses()[0].id);}catch{this.providerError.set('دریافت کسب‌وکار ناموفق بود.');}}
  async selectBusiness(id:number){if(this.busy())return;this.busy.set(true);this.ready.set(false);this.businessId.set(id);this.api.selectedBusinessId=id;this.clients.set([]);this.clientVisits.set([]);this.clientId.set(null);this.visitClient.reset();this.providerEditId.set(null);try{const base='/businesses/'+id;const [clients,visits,services,categories,fields]=await Promise.all([this.api.get<Client[]>(base+'/customer-records'),this.api.get<VisitRow[]>(base+'/customer-visits'),this.api.get<ServiceRow[]>(base+'/services'),this.api.get<NamedRow[]>('/categories'),this.api.get<FieldDefinition[]>('/fields')]);this.clients.set(clients.map(c=>({...c,confirmed:false})));this.clientVisits.set(visits.map(toServiceVisit));this.catalogFields.set(fields);this.catalogServices.set(services);this.catalogCategories.set(categories);this.chooseVisitCategory('');this.ready.set(true);this.providerError.set('');const requested=Number(this.route.snapshot.queryParamMap.get('clientId'));if(this.key==='clients'&&this.clients().some(c=>c.id===requested))this.openClient(requested);}catch{this.providerError.set('دریافت اطلاعات ناموفق بود.');}finally{this.busy.set(false);}}
  private base(){return '/businesses/'+this.businessId();}
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly selectedServices=businessServices;
  readonly providerPanel=signal<'list'|'add'|'confirm'|'detail'|'visit'|'history'>(this.key==='visit'?'visit':this.key==='history'?'history':'list');
  readonly clients=signal<Client[]>([]);
  readonly clientVisits=signal<ServiceVisit[]>([]);
  readonly clientId=signal<number|null>(null);
  readonly activeClient=computed(()=>this.clients().find(c=>c.id===this.clientId()));
  readonly shownClients=computed(()=>this.clients().filter(c=>`${c.name} ${c.mobile}`.includes(this.query().trim())));
  readonly shownClientVisits=computed(()=>this.clientVisits().filter(v=>this.clientId()===null||v.clientId===this.clientId()).slice().sort((a,b)=>b.date.localeCompare(a.date)));
  readonly clientName=new FormControl('',{nonNullable:true});
  readonly clientMobile=new FormControl('',{nonNullable:true});
  readonly consent=new FormControl(false,{nonNullable:true});
  readonly visitClient=new FormControl<number|null>(null);
  readonly visitCategory=signal(businessCategory());
  readonly visitService=new FormControl('',{nonNullable:true});
  readonly visitServiceName=signal('');
  readonly visitServiceOptions=computed(()=>this.catalogServices().filter(row=>String(row.categoryId)===this.visitCategory()).map(row=>({id:row.id,values:{name:row.name}})));
  readonly dynamicFields=signal<(DynamicField & {control:FormControl<string>})[]>([]);
  private makeFields(definitions:DynamicField[],snapshots:FieldSnapshot[]=[]){return definitions.map(f=>({...f,control:new FormControl(snapshots.find(x=>x.id===f.id)?.value??'',{nonNullable:true})}));}
  chooseVisitCategory(id:string){this.visitCategory.set(id);this.visitService.reset();this.dynamicFields.set(this.makeFields(this.catalogFields().filter(f=>String(f.categoryId)===id)));}
  readonly visitCategoryName=computed(()=> this.catalogCategories().find(row=>String(row.id)===this.visitCategory())?.name??'دسته‌بندی');
  readonly serviceDate=new FormControl(this.localDate(new Date()),{nonNullable:true});
  readonly nextDate=new FormControl('',{nonNullable:true});
  readonly serviceNote=new FormControl('',{nonNullable:true});
  readonly providerEditId=signal<number|null>(null);
  readonly providerError=signal('');
  followingDay(value:string){const d=parseDay(value);if(!d)return '';d.setDate(d.getDate()+1);return isoDay(d);}
  localDate(d:Date){return isoDay(d);}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=parseDay(value);return d?this.formatDate(d):'تاریخ نامعتبر';}
  openProviderPanel(panel:'list'|'add'|'confirm'|'detail'|'visit'|'history'){this.providerError.set('');this.notice.set('');this.providerPanel.set(panel);}
  startAddClient(){this.clientName.reset();this.clientMobile.reset();this.consent.reset();this.openProviderPanel('add');}
  prepareClient(){const mobile=canonicalMobile(this.clientMobile.value);if(!mobile||!this.clientName.value.trim()){this.providerError.set('نام و شماره موبایل معتبر وارد کنید.');return;}if(this.clients().some(c=>c.mobile===mobile)){this.providerError.set('این شماره در فهرست نمونه موجود است.');return;}this.openProviderPanel('confirm');}
  async confirmClient(){const mobile=canonicalMobile(this.clientMobile.value);const name=this.clientName.value.trim();if(!mobile||!name||!this.consent.value||!this.ready()||this.busy())return;this.busy.set(true);try{const result=await this.api.post(this.base()+'/customer-records',{name,mobile}) as {id:number};this.clients.update(c=>[...c,{id:result.id,name,mobile,confirmed:false}]);this.openClient(result.id);this.notice.set('مشتری آزمایشی ذخیره شد.');}catch{this.providerError.set('ذخیره مشتری ناموفق بود؛ شماره تکراری یا خطای ارتباط.');}finally{this.busy.set(false);}}

  openClient(id:number){if(!this.clients().some(c=>c.id===id))return;this.clientId.set(id);this.openProviderPanel('detail');}
  clientLabel(id:number){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
  openHistory(){this.clientId.set(null);this.openProviderPanel('history');}
  startProviderVisit(id:number|null=null){this.providerEditId.set(null);this.visitClient.setValue(id);this.chooseVisitCategory('');this.visitServiceName.set('');this.serviceDate.setValue(this.localDate(new Date()));this.nextDate.reset();this.serviceNote.reset();this.openProviderPanel('visit');}
  editProviderVisit(v:ServiceVisit){this.providerEditId.set(v.id);this.visitClient.setValue(v.clientId);this.visitCategory.set(v.categoryId);this.visitService.setValue(v.serviceId);this.visitServiceName.set(v.service);this.dynamicFields.set(this.makeFields(v.customFields,v.customFields));this.serviceDate.setValue(v.date);this.nextDate.setValue(v.nextDate);this.serviceNote.setValue(v.note);this.openProviderPanel('visit');}
  async saveProviderVisit(){
    if(!this.ready()||this.busy())return;
    const clientId=this.visitClient.value;
    const previous=this.clientVisits().find(v=>v.id===this.providerEditId());
    const serviceId=previous?.serviceId??this.visitService.value;
    const service=previous?.service??this.visitServiceOptions().find(row=>String(row.id)===serviceId)?.values['name'];
    const categoryId=previous?.categoryId??this.visitCategory();
    const date=this.serviceDate.value,nextDate=this.nextDate.value;
    if(clientId===null||!this.clients().some(c=>c.id===clientId)||!service){this.providerError.set('مشتری، دسته‌بندی و نوع خدمت را مشخص کنید.');return;}
    if(!validVisitDates(date,nextDate,this.localDate(new Date()))){this.providerError.set('تاریخ مراجعه یا تاریخ مراجعه بعدی معتبر نیست.');return;}
    const fields:{id:number;value:string}[]=[];
    for(const field of this.dynamicFields()) {const checked=validateField(field,field.control.value);if(!checked.valid||checked.value.length>200){this.providerError.set('مقدار فیلد «'+field.label+'» معتبر نیست.');return;}fields.push({id:field.id,value:checked.value});}
    this.busy.set(true);
    try{await this.api.post(this.base()+'/customer-visits',{id:previous?.id??null,clientId,serviceId:Number(serviceId),date,nextDate:nextDate||null,note:this.serviceNote.value.trim(),fields});}catch{this.providerError.set('ذخیره مراجعه ناموفق بود.');return;}finally{this.busy.set(false);}
    await this.selectBusiness(this.businessId()!);if(this.ready()){this.openClient(clientId);this.notice.set('مراجعه ذخیره شد.');}
  }

  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly todayIso=this.localDate(new Date());
}
