import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

type Field = { key: string; label: string; type?: 'number' | 'select'; options?: string[] };
type Entry = { id: number; values: Record<string,string>; active: boolean; created: Date };
const pages: Record<string,{title:string; fields:Field[]}> = {
 users:{title:'مدیریت کاربران',fields:[{key:'name',label:'نام نمایشی'},{key:'role',label:'نقش',type:'select',options:['مشتری','خدمات‌دهنده']}]},
 businesses:{title:'مدیریت کسب‌وکارها',fields:[{key:'name',label:'نام کسب‌وکار'},{key:'category',label:'دسته‌بندی'}]},
 categories:{title:'مدیریت دسته‌بندی‌ها',fields:[{key:'name',label:'نام دسته'},{key:'parent',label:'دسته والد'}]},
 services:{title:'مدیریت خدمات',fields:[{key:'name',label:'نام خدمت'},{key:'category',label:'دسته‌بندی'}]},
 fields:{title:'فیلدهای اختصاصی',fields:[{key:'name',label:'نام فیلد'},{key:'category',label:'دسته‌بندی'},{key:'type',label:'نوع',type:'select',options:['متنی','عددی','انتخابی']},{key:'required',label:'الزامی',type:'select',options:['بله','خیر']}]},
 reminders:{title:'تنظیمات یادآوری',fields:[{key:'name',label:'دسته‌بندی'},{key:'days',label:'فاصله مراجعه (روز)',type:'number'}]},
 sms:{title:'مدیریت پیامک',fields:[{key:'price',label:'تعرفه نمونه (ریال)',type:'number'}]},
 reviews:{title:'مدیریت نظرات',fields:[{key:'name',label:'عنوان نظر'},{key:'comment',label:'متن نظر'}]},
 tickets:{title:'مدیریت تیکت‌ها',fields:[{key:'name',label:'موضوع'},{key:'reply',label:'پاسخ آزمایشی'},{key:'status',label:'وضعیت',type:'select',options:['باز','بسته']}]}
};
const data=signal<Record<string,Entry[]>>({}); let nextId=1;
@Component({selector:'pertime-admin-workspace-preview',imports:[RouterLink,ReactiveFormsModule],templateUrl:'./admin-preview.html',styleUrl:'./admin-preview.scss'})
export class AdminPreview {
 readonly route=inject(ActivatedRoute); readonly key=this.route.snapshot.data['screen'] as string;
 readonly pages=Object.entries(pages); readonly page=pages[this.key]; readonly data=data;
 readonly query=signal(''); readonly editing=signal<number|null>(null); readonly open=signal(false); readonly error=signal('');
 readonly fields=(this.page?.fields??[]).map(field=>({...field,control:new FormControl('',{nonNullable:true})}));
 readonly entries=computed(()=>(data()[this.key]??[]).filter(row=>Object.values(row.values).some(v=>v.includes(this.query().trim()))));
 readonly date=(d:Date)=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(d);
 readonly count=(n:number)=>new Intl.NumberFormat('fa-IR').format(n);
 start(row?:Entry){this.editing.set(row?.id??null);for(const field of this.fields)field.control.setValue(row?.values[field.key]??'');this.error.set('');this.open.set(true);}
 save(){const values=Object.fromEntries(this.fields.map(f=>[f.key,f.control.value.trim()]));if(this.fields.some(f=>!values[f.key]||(f.type==='number'&&(!/^\d+$/.test(values[f.key])||!Number.isSafeInteger(Number(values[f.key])))))){this.error.set('تمام مقادیر را به‌صورت معتبر وارد کنید.');return;}const id=this.editing();data.update(all=>({...all,[this.key]:id===null?[...(all[this.key]??[]),{id:nextId++,values,active:true,created:new Date()}]:(all[this.key]??[]).map(r=>r.id===id?{...r,values}:r)}));this.open.set(false);}
 toggle(id:number){data.update(all=>({...all,[this.key]:(all[this.key]??[]).map(r=>r.id===id?{...r,active:!r.active}:r)}));}
}
