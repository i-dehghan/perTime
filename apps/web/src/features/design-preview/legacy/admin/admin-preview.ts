import { WorkspaceApi, type NamedRow, type FieldDefinition } from '../../../shared/infrastructure/workspace-api';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { PreviewDialog } from '../../../shared/preview-dialog';
import { previewData as data, nextPreviewId } from '../../../shared/preview-catalog';
import { type PreviewEntry as Entry, categoriesOf, normalizeDigits, validateCatalog, splitOptions } from '../../../catalog/domain/preview-catalog-model';

type Field = { key: string; label: string; type?: 'number' | 'select' | 'category'; options?: string[]; optional?:boolean };
const pages: Record<string,{title:string; fields:Field[]}> = {
 users:{title:'مدیریت کاربران',fields:[{key:'name',label:'نام نمایشی'},{key:'role',label:'نقش',type:'select',options:['مشتری','خدمات‌دهنده']}]},
 businesses:{title:'مدیریت کسب‌وکارها',fields:[{key:'name',label:'نام کسب‌وکار'},{key:'category',label:'دسته‌بندی',type:'category'}]},
 categories:{title:'مدیریت دسته‌بندی‌ها',fields:[{key:'name',label:'نام دسته'},{key:'parent',label:'دسته والد',type:'category',optional:true}]},
 services:{title:'مدیریت خدمات',fields:[{key:'name',label:'نام خدمت'},{key:'category',label:'دسته‌بندی',type:'category'}]},
 fields:{title:'فیلدهای اختصاصی',fields:[{key:'name',label:'نام فیلد'},{key:'category',label:'دسته‌بندی',type:'category'},{key:'type',label:'نوع',type:'select',options:['متنی','عددی','انتخابی']},{key:'required',label:'الزامی',type:'select',options:['بله','خیر']},{key:'options',label:'گزینه‌ها (جداشده با ویرگول فارسی)',optional:true}]},
 reminders:{title:'تنظیمات یادآوری',fields:[{key:'name',label:'دسته‌بندی'},{key:'days',label:'فاصله مراجعه (روز)',type:'number'}]},
 sms:{title:'مدیریت پیامک',fields:[{key:'price',label:'تعرفه نمونه (ریال)',type:'number'}]},
 reviews:{title:'مدیریت نظرات',fields:[{key:'name',label:'عنوان نظر'},{key:'comment',label:'متن نظر'}]},
 tickets:{title:'مدیریت تیکت‌ها',fields:[{key:'name',label:'موضوع'},{key:'reply',label:'پاسخ آزمایشی'},{key:'status',label:'وضعیت',type:'select',options:['باز','بسته']}]}
};
@Component({selector:'pertime-admin-workspace-preview',imports:[RouterLink,ReactiveFormsModule,PreviewDialog],templateUrl:'./admin-preview.html',styleUrl:'./admin-preview.scss'})
export class AdminPreview {
 readonly route=inject(ActivatedRoute); readonly key=this.route.snapshot.data['screen'] as string;
 readonly pages=Object.entries(pages); readonly page: {title:string; fields:Field[]} | undefined = pages[this.key]; readonly data=data;
 readonly query=signal(''); readonly editing=signal<number|null>(null); readonly open=signal(false); readonly error=signal('');
 private readonly api=inject(WorkspaceApi);
 readonly connected=signal(false); readonly checking=signal(true); readonly busy=signal(false);
 readonly serverRows=signal<NamedRow[]>([]); readonly serverError=signal(''); readonly serverName=new FormControl('',{nonNullable:true});
 constructor(){if(this.key==='categories'||this.key==='fields')void this.detect();else this.checking.set(false);}
 private async detect(){try{const status=await this.api.status();if(status.workspace===true){this.connected.set(true);await this.loadServer();}}catch{this.serverError.set('وضعیت سرور مشخص نیست.');}finally{this.checking.set(false);}}
 async loadServer(){if(this.busy())return;this.busy.set(true);this.serverError.set('');try{await this.api.post('/login/admin',{});this.serverRows.set(await this.api.get<NamedRow[]>('/categories'));if(this.key==='fields')this.serverFields.set(await this.api.get<FieldDefinition[]>('/fields'));}catch{this.serverError.set('دریافت دسته‌بندی‌ها ناموفق بود.');}finally{this.busy.set(false);}}
 async addServer(){const name=this.serverName.value.trim();if(!name||name.length>120||this.busy())return;this.busy.set(true);this.serverError.set('');try{await this.api.post('/login/admin',{});await this.api.post('/categories',{name});this.serverName.reset();this.serverRows.set(await this.api.get<NamedRow[]>('/categories'));}catch{this.serverError.set('ثبت یا دریافت دسته‌بندی ناموفق بود.');}finally{this.busy.set(false);}}
 serverCategoryLabel(id:number){return this.serverRows().find(c=>c.id===id)?.name??String(id);}
 readonly serverFields=signal<FieldDefinition[]>([]);
 readonly fieldCategory=new FormControl('',{nonNullable:true});
 readonly fieldType=new FormControl('text',{nonNullable:true});
 readonly fieldRequired=new FormControl(false,{nonNullable:true});
 readonly fieldOptions=new FormControl('',{nonNullable:true});
 async addField(){if(this.busy())return;const label=this.serverName.value.trim(),categoryId=Number(this.fieldCategory.value),type=this.fieldType.value,options=type==='select'?splitOptions(this.fieldOptions.value):[];if(!label||!this.serverRows().some(c=>c.id===categoryId)||(type==='select'&&options.length<2)){this.serverError.set('نام، دسته و گزینه‌های معتبر وارد کنید.');return;}this.busy.set(true);this.serverError.set('');try{await this.api.post('/login/admin',{});await this.api.post('/fields',{label,categoryId,type,required:this.fieldRequired.value,options});this.serverName.reset();this.fieldOptions.reset();this.serverFields.set(await this.api.get<FieldDefinition[]>('/fields'));}catch{this.serverError.set('ثبت یا دریافت فیلد ناموفق بود.');}finally{this.busy.set(false);}}
 readonly fields=(this.page?.fields??[]).map(field=>({...field,control:new FormControl('',{nonNullable:true})}));
 readonly entries=computed(()=>(data()[this.key]??[]).filter(row=>this.fields.some(f=>this.displayValue(f,row.values[f.key]??'').includes(this.query().trim()))));
 readonly date=(d:Date)=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(d);
 readonly count=(n:number)=>new Intl.NumberFormat('fa-IR').format(n);
 readonly categoryOptions=computed(()=>categoriesOf(data()));
 categoryLabel(id:string){return (data()['categories']??[]).find(row=>String(row.id)===id)?.values['name']??(id||'بدون والد');}
 showField(field:Field){return field.key!=='options'||this.fields.find(f=>f.key==='type')?.control.value==='انتخابی';}
 displayValue(field:Field,value:string){return field.type==='category'?this.categoryLabel(value):value;}
 start(row?:Entry){this.editing.set(row?.id??null);for(const field of this.fields)field.control.setValue(row?.values[field.key]??'');this.error.set('');this.open.set(true);}
 save(){const values=Object.fromEntries(this.fields.map(f=>[f.key,f.type==='number'?normalizeDigits(f.control.value.trim()):f.control.value.trim()]));if(this.fields.some(f=>(!f.optional&&!values[f.key])||(f.type==='number'&&(!/^\d+$/.test(values[f.key])||!Number.isSafeInteger(Number(values[f.key]))))||(f.type==='select'&&!f.options?.includes(values[f.key])))){this.error.set('تمام مقادیر را به‌صورت معتبر وارد کنید.');return;}const id=this.editing();const error=validateCatalog(data(),this.key,values,id);if(error){this.error.set(error);return;}data.update(all=>({...all,[this.key]:id===null?[...(all[this.key]??[]),{id:nextPreviewId(),values,active:true,created:new Date()}]:(all[this.key]??[]).map(r=>r.id===id?{...r,values}:r)}));this.open.set(false);}
 toggle(id:number){data.update(all=>({...all,[this.key]:(all[this.key]??[]).map(r=>r.id===id?{...r,active:!r.active}:r)}));}
}
