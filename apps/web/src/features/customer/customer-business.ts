import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { JalaliPicker } from '../design-preview/jalali-picker';
import { previewData } from '../shared/preview-catalog';
import { categoriesOf, servicesOf } from '../shared/preview-catalog-model';
import { isoDay, parseDay, jalaliFormat } from '../design-preview/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';
import { PreviewDialog } from '../shared/preview-dialog';
import { previewVisits, customerCategory, savedCategories, customerReviews, allocateDemoId } from '../design-preview/preview-state';
import { toggleSaved } from '../design-preview/preview-interactions';

@Component({selector:'pertime-customer-business',imports:[RouterLink,ReactiveFormsModule,JalaliPicker,PreviewDialog],templateUrl:'./customer-business.html'})
export class CustomerBusinessPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly notice=signal('');
  readonly detailTab=signal(this.key==='reviews'?'reviews':this.key==='appointments'?'visits':'info');
  readonly saved=computed(()=>savedCategories().includes(customerCategory()));
  toggleBookmark(){const id=customerCategory();if(!id||!categoriesOf(previewData()).some(row=>String(row.id)===id))return;savedCategories.update(items=>toggleSaved(items,id));}
  readonly visitDays=previewVisits;
  readonly cancelId=signal<number|null>(null);
  cancelVisit(id:number){if(this.cancelId()!==id)return;this.visitDays.update(items=>items.map(v=>v.id===id?{...v,status:'cancelled'}:v));this.cancelId.set(null);this.save();}
  readonly editId=signal<number|null>(null);
  editVisit(id:number){const v=this.visitDays().find(item=>item.id===id&&item.status==='active');if(!v)return;this.editId.set(id);this.bookingDate.setValue(isoDay(v.date));this.pickedDate.set(v.date);this.pickedTime.set(v.time);this.bookingPreview.set(null);this.notice.set('');}
  readonly editing=computed(()=>this.editId()!==null);
  readonly selectedVisit=signal<number|null>(null);
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly ratings=[5,4,3,2,1].map((stars,index)=>({stars,count:[8,4,2,1,1][index]}));
  readonly sampleReviews=[{id:1,name:'کاربر نمونه ۱',stars:5,comment:'از خدمات راضی بودم.'},{id:2,name:'کاربر نمونه ۲',stars:4,comment:'برخورد مناسب بود.'}];
  readonly rating=signal(0);
  readonly reviewText=new FormControl('',{nonNullable:true});
  readonly addedReviews=customerReviews;
  addReview(){if(!Number.isInteger(this.rating())||this.rating()<1||this.rating()>5)return;this.addedReviews.update(items=>[...items,{id:allocateDemoId(),name:'نظر آزمایشی شما',stars:this.rating(),comment:this.reviewText.value.trim()}]);this.rating.set(0);this.reviewText.reset();this.save();}
  readonly bookingDate = new FormControl('',{nonNullable:true});
  readonly pickedDate = signal<Date | null>(null);
  readonly pickedTime = signal('');
  readonly slots = ['09:00','10:00','11:30','14:00','16:00'];
  readonly todayKey = this.dayKey(new Date());
  dayKey(date:Date){return Number(isoDay(date).replace(/-/g,''));}
  chooseDayKey(value:string){const date=parseDay(value);if(date)this.chooseDay(date);}
  chooseDay(date:Date){if(this.dayKey(date)<this.todayKey)return;this.pickedDate.set(date);this.pickedTime.set('');this.notice.set('');}
  readonly bookingPreview=signal<{date:Date,time:string}|null>(null);
  confirmBooking(){const date=this.pickedDate();const time=this.pickedTime();if(!date||!this.slots.includes(time)||this.dayKey(date)<this.todayKey)return;const id=this.editId();if(id!==null){if(!this.visitDays().some(v=>v.id===id&&v.status==='active')){this.notice.set('این وقت دیگر قابل ویرایش نیست.');return;}this.visitDays.update(items=>items.map(v=>v.id===id&&v.status==='active'?{...v,date,time}:v));this.editId.set(null);}else{this.visitDays.update(items=>[...items,{id:allocateDemoId(),date,time,status:'active'}]);}this.bookingPreview.set({date,time});this.notice.set('وقت آزمایشی ثبت شد؛ رزرو واقعی انجام نشده است.');}
  readonly selectedService=signal<string|null>(null);
  readonly hoursExpanded=signal(false);
  readonly historyExpanded=signal(false);
  readonly sampleHistory=[{id:1,date:new Date(2026,8,15,12),service:'تعویض روغن'},{id:2,date:new Date(2026,5,15,12),service:'فیلتر روغن'}];
  readonly services=computed(()=>servicesOf(previewData(),customerCategory()).map(row=>row.values['name']));
  localDate(d:Date){return isoDay(d);}
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  readonly todayIso=this.localDate(new Date());
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
