import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { canonicalMobile, validVisitDates, type ServiceVisit } from '../design-preview/provider-client-model';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf, fieldsOf, validateField, type DynamicField, type FieldSnapshot } from '../shared/preview-catalog-model';
import { isoDay, parseDay, jalaliFormat } from '../design-preview/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';
import { providerClients, providerVisits, businessCategory, businessServices, allocateClientId, allocateServiceVisitId, savedCategories } from '../design-preview/preview-state';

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
  readonly categories=computed(()=>categoriesOf(previewData()).filter(row=>this.key!=='saved'||savedCategories().includes(String(row.id))));
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly selectedServices=businessServices;
  readonly providerPanel=signal<'list'|'add'|'confirm'|'detail'|'visit'|'history'>(this.key==='visit'?'visit':this.key==='history'?'history':'list');
  readonly clients=providerClients;
  readonly clientVisits=providerVisits;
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
  readonly visitServiceOptions=computed(()=>servicesOf(previewData(),this.visitCategory()).filter(row=>this.visitCategory()!==businessCategory()||!this.selectedServices().length||this.selectedServices().includes(String(row.id))));
  readonly dynamicFields=signal<(DynamicField & {control:FormControl<string>})[]>(this.makeFields(fieldsOf(previewData(),businessCategory())));
  private makeFields(definitions:DynamicField[],snapshots:FieldSnapshot[]=[]){return definitions.map(f=>({...f,control:new FormControl(snapshots.find(x=>x.id===f.id)?.value??'',{nonNullable:true})}));}
  chooseVisitCategory(id:string){this.visitCategory.set(id);this.visitService.reset();this.dynamicFields.set(this.makeFields(fieldsOf(previewData(),id)));}
  readonly visitCategoryName=computed(()=> (previewData()['categories']??[]).find(row=>String(row.id)===this.visitCategory())?.values['name']??'دسته‌بندی نمونه');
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
  confirmClient(){const mobile=canonicalMobile(this.clientMobile.value);const name=this.clientName.value.trim();if(!mobile||!name||!this.consent.value||this.clients().some(c=>c.mobile===mobile))return;const id=allocateClientId();this.clients.update(c=>[...c,{id,name,mobile,confirmed:false}]);this.clientMobile.reset();this.clientName.reset();this.consent.reset();this.openClient(id);this.notice.set('مشتری آزمایشی اضافه شد؛ شماره واقعاً تأیید نشده است.');}
  openClient(id:number){if(!this.clients().some(c=>c.id===id))return;this.clientId.set(id);this.openProviderPanel('detail');}
  clientLabel(id:number){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
  openHistory(){this.clientId.set(null);this.openProviderPanel('history');}
  startProviderVisit(id:number|null=null){this.providerEditId.set(null);this.visitClient.setValue(id);this.chooseVisitCategory(businessCategory());this.visitServiceName.set('');this.serviceDate.setValue(this.localDate(new Date()));this.nextDate.reset();this.serviceNote.reset();this.openProviderPanel('visit');}
  editProviderVisit(v:ServiceVisit){this.providerEditId.set(v.id);this.visitClient.setValue(v.clientId);this.visitCategory.set(v.categoryId);this.visitService.setValue(v.serviceId);this.visitServiceName.set(v.service);this.dynamicFields.set(this.makeFields(v.customFields,v.customFields));this.serviceDate.setValue(v.date);this.nextDate.setValue(v.nextDate);this.serviceNote.setValue(v.note);this.openProviderPanel('visit');}
  saveProviderVisit(){
    const clientId=this.visitClient.value;
    const previous=this.clientVisits().find(v=>v.id===this.providerEditId());
    const serviceId=previous?.serviceId??this.visitService.value;
    const service=previous?.service??this.visitServiceOptions().find(row=>String(row.id)===serviceId)?.values['name'];
    const categoryId=previous?.categoryId??this.visitCategory();
    const date=this.serviceDate.value,nextDate=this.nextDate.value;
    if(clientId===null||!this.clients().some(c=>c.id===clientId)||!service){this.providerError.set('مشتری، دسته‌بندی و نوع خدمت را مشخص کنید.');return;}
    if(!validVisitDates(date,nextDate,this.localDate(new Date()))){this.providerError.set('تاریخ مراجعه یا تاریخ مراجعه بعدی معتبر نیست.');return;}
    const customFields:FieldSnapshot[]=[];
    for(const field of this.dynamicFields()){
      const checked=validateField(field,field.control.value);
      if(!checked.valid){this.providerError.set('مقدار فیلد «'+field.label+'» معتبر نیست.');return;}
      customFields.push({id:field.id,label:field.label,type:field.type,required:field.required,options:[...field.options],value:checked.value});
    }
    const id=previous?.id??allocateServiceVisitId();
    const visit:ServiceVisit={id,clientId,service,serviceId,categoryId,date,nextDate,customFields,note:this.serviceNote.value.trim()};
    this.clientVisits.update(items=>items.some(v=>v.id===id)?items.map(v=>v.id===id?visit:v):[...items,visit]);
    this.openClient(clientId);this.notice.set('مراجعه فقط در حافظه پیش‌نمایش ثبت شد.');
  }
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly todayIso=this.localDate(new Date());
}
