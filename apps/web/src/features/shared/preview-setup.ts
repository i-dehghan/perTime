import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf } from '../shared/preview-catalog-model';
import { customer, provider } from '../design-preview/preview-screens';
import { workHours, businessDraft, businessCategory, customerCategory, businessServices, customerDraft, savedCategories } from '../design-preview/preview-state';
import { validWorkHours } from '../design-preview/preview-interactions';

@Component({selector:'pertime-preview-setup',imports:[RouterLink,ReactiveFormsModule],templateUrl:'./preview-setup.html'})
export class PreviewSetup {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly backPath=(()=>{
    const parents:Record<string,string> = this.role==='customer'
      ? {home:'/customer',details:'/customer/businesses',appointments:'/customer/details',reviews:'/customer/details',booking:'/customer/appointments',contacts:'/customer/messages',chat:'/customer/messages',edit:'/customer/profile',requests:'/customer/profile',saved:'/customer/profile'}
      : {home:'/provider',onboarding:'/provider',setup:'/provider/onboarding',category:'/provider/setup',services:'/provider/category',schedule:'/provider/profile',visit:'/provider/clients',history:'/provider/clients',recharge:'/provider/wallet',wallet:'/provider/profile',edit:'/provider/profile',contacts:'/provider/messages',chat:'/provider/messages'};
    return parents[this.key]??this.path+'/home';
  })();
  readonly query=signal('');
  readonly fields=(this.screen?.fields??[]).map(label=>({label,control:new FormControl((this.role==='provider' ? businessDraft() : customerDraft())[label]??'',{nonNullable:true})}));
  readonly notice=signal('');
  readonly categories=computed(()=>categoriesOf(previewData()).filter(row=>this.key!=='saved'||savedCategories().includes(String(row.id))));
  readonly selected=signal(this.role==='provider'?businessCategory():customerCategory());
  readonly selectedCategory=computed(()=>this.categories().find(row=>String(row.id)===this.selected()));
  chooseCategory(value:string){if(!this.categories().some(row=>String(row.id)===value))return;this.selected.set(value);if(this.role==='provider'&&businessCategory()!==value){businessCategory.set(value);businessServices.set([]);}else if(this.role==='customer')customerCategory.set(value);}
  readonly setupError=signal('');
  saveSetup(){if(this.fields.some(f=>!f.control.value.trim())){this.setupError.set('تمام اطلاعات را وارد کنید.');return;}this.setupError.set('');const target=this.role==='provider'?businessDraft:customerDraft;target.set(Object.fromEntries(this.fields.map(f=>[f.label,f.control.value.trim()])));this.save();}
  readonly introStep=signal(0);
  nextIntro(){this.introStep.update(i=>Math.min(2,i+1));}
  readonly introTitles=['خدماتت رو ثبت کن، بقیه‌ش با پرتایم','نه مشتری فراموش می‌کنه، نه خدمات عقب می‌افته','همیشه سر وقت، نه فراموشی، نه تأخیر'];
  readonly saved=computed(()=>savedCategories().includes(customerCategory()));
  readonly services=computed(()=>servicesOf(previewData(),customerCategory()).map(row=>row.values['name']));
  readonly selectedServices=businessServices;
  readonly availableServices=computed(()=>servicesOf(previewData(),businessCategory()));
  readonly validSelectedServices=computed(()=>this.availableServices().filter(row=>this.selectedServices().includes(String(row.id))));
  toggleService(id:string){if(!this.availableServices().some(row=>String(row.id)===id))return;this.selectedServices.update(items=>items.includes(id)?items.filter(item=>item!==id):[...items,id]);}
  readonly nextRoute:Record<string,string>={setup:'/provider/category',category:'/provider/services',services:'/provider/schedule',schedule:'/provider/home'};
  readonly days=['شنبه','یکشنبه','دوشنبه','سه‌شنبه','چهارشنبه','پنجشنبه','جمعه'].map((label,i)=>{const d=workHours()[i];return {label,enabled:new FormControl(d.enabled,{nonNullable:true}),start:new FormControl(d.start,{nonNullable:true}),end:new FormControl(d.end,{nonNullable:true}),second:new FormControl(d.second,{nonNullable:true}),start2:new FormControl(d.start2,{nonNullable:true}),end2:new FormControl(d.end2,{nonNullable:true})};});
  readonly hoursError=signal('');
  saveHours(){const values=this.days.map(d=>({enabled:d.enabled.value,start:d.start.value,end:d.end.value,second:d.second.value,start2:d.start2.value,end2:d.end2.value}));if(!validWorkHours(values)){this.hoursError.set('بازه‌های کاری باید معتبر و بدون هم‌پوشانی باشند.');this.notice.set('');return;}workHours.set(values);this.hoursError.set('');this.save();}
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
