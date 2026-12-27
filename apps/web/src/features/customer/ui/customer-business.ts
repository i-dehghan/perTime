import { CustomerConnected, CustomerConnection } from './customer-connected';
import { Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { JalaliPicker } from '../../design-preview/jalali-picker';
import { isoDay, parseDay, jalaliFormat } from '../../shared/domain/jalali-date';
import { customer } from '../../design-preview/preview-screens';
import { PreviewDialog } from '../../shared/preview-dialog';
import { IranMap } from '../../shared/iran-map';
import { tehranClock } from '../../shared/domain/persian-time-model';
import { previewVisits, customerReviews, allocateDemoId } from '../../design-preview/preview-state';
import { toggleSaved } from '../../design-preview/preview-interactions';
import { availableBusinesses, savedBusinessIds } from './business-directory-state';
import { businessRating, forBusiness, isBusinessOpen, resolveBusiness, weekdays } from '../domain/business-directory-model';

@Component({selector:'pertime-customer-business',imports:[CustomerConnected,RouterLink,ReactiveFormsModule,JalaliPicker,PreviewDialog,IranMap],templateUrl:'./customer-business.html',styleUrl:'./customer-business.scss'})
export class CustomerBusinessPreview {
  readonly connection=new CustomerConnection();
  private readonly route=inject(ActivatedRoute);
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly screen=customer[this.key];
  readonly routeParams=toSignal(this.route.queryParamMap,{initialValue:this.route.snapshot.queryParamMap});
  readonly business=computed(()=>resolveBusiness(availableBusinesses(),this.routeParams().get('business')));
  readonly notice=signal('');
  readonly detailTab=signal(this.key==='reviews'?'reviews':this.key==='appointments'?'visits':'info');
  readonly saved=computed(()=>{const b=this.business();return !!b&&savedBusinessIds().includes(b.id);});
  toggleBookmark(){const b=this.business();if(b)savedBusinessIds.update(items=>toggleSaved(items,b.id));}
  readonly visitDays=computed(()=>{const b=this.business();return b?forBusiness(previewVisits(),b.id).sort((a,b)=>a.date.getTime()-b.date.getTime()||a.time.localeCompare(b.time)):[];});
  readonly selectedVisit=signal<number|null>(null);
  readonly cancelId=signal<number|null>(null);
  cancelVisit(id:number){
    const b=this.business();if(!b||this.cancelId()!==id||!this.visitDays().some(v=>v.id===id&&v.status==='active'))return;
    previewVisits.update(items=>items.map(v=>v.businessId===b.id&&v.id===id?{...v,status:'cancelled'}:v));
    if(this.editId()===id)this.resetBooking();
    this.cancelId.set(null);this.save();
  }
  readonly editId=signal<number|null>(null);
  editVisit(id:number){
    const v=this.visitDays().find(item=>item.id===id&&item.status==='active');if(!v)return;
    this.selectedVisit.set(id);this.editId.set(id);this.bookingDate.setValue(isoDay(v.date));this.pickedDate.set(v.date);this.pickedTime.set(v.time);this.bookingPreview.set(null);this.notice.set('');
  }
  readonly editing=computed(()=>this.editId()!==null);
  readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly decimal=new Intl.NumberFormat('fa-IR',{minimumFractionDigits:1,maximumFractionDigits:1});
  readonly ratingSummary=computed(()=>{const b=this.business();return b?businessRating(b,customerReviews()):{score:0,count:0,counts:[0,0,0,0,0]};});
  readonly ratings=computed(()=>this.ratingSummary().counts.map((count,i)=>({stars:5-i,count})));
  readonly sampleReviews=computed(()=>{
    const b=this.business();return b?[{id:-1,name:'کاربر نمونه ۱',stars:5,comment:'از خدمات راضی بودم.'},{id:-2,name:'کاربر نمونه ۲',stars:4,comment:'برخورد مناسب بود.'}]:[];
  });
  readonly rating=signal(0);
  readonly reviewText=new FormControl('',{nonNullable:true});
  readonly addedReviews=computed(()=>{const b=this.business();return b?forBusiness(customerReviews(),b.id):[];});
  addReview(){const b=this.business();if(!b||!Number.isInteger(this.rating())||this.rating()<1||this.rating()>5)return;customerReviews.update(items=>[...items,{id:allocateDemoId(),businessId:b.id,name:'نظر آزمایشی شما',stars:this.rating(),comment:this.reviewText.value.trim()}]);this.rating.set(0);this.reviewText.reset();this.save();}
  readonly bookingDate=new FormControl('',{nonNullable:true});
  readonly pickedDate=signal<Date|null>(null);
  readonly pickedTime=signal('');
  readonly slots=['09:00','10:00','11:30','14:00','16:00'];
  get todayKey(){return Number(this.todayIso.replace(/-/g,""));}
  dayKey(date:Date){return Number(isoDay(date).replace(/-/g,''));}
  chooseDayKey(value:string){const date=parseDay(value);if(date)this.chooseDay(date);}
  chooseDay(date:Date){if(this.dayKey(date)<this.todayKey)return;this.pickedDate.set(date);this.pickedTime.set('');this.notice.set('');}
  readonly bookingPreview=signal<{date:Date;time:string}|null>(null);
  readonly selectedService=signal<number|null>(null);
  readonly bookingService=computed(()=>{
    const b=this.business();if(!b)return undefined;
    return b.services.find(s=>s.id===this.selectedService())??b.services[0];
  });
  readonly selectedServiceDetail=computed(()=>this.business()?.services.find(s=>s.id===this.selectedService()));
  readonly hoursExpanded=signal(false);
  readonly historyExpanded=signal(false);
  readonly sampleHistory=computed(()=>{
    const b=this.business();if(!b)return [];
    return b.services.slice(0,2).map((service,i)=>({id:service.id,service:service.name,date:new Date(this.clock().getFullYear(),this.clock().getMonth()-3*(i+1),15,12)}));
  });
  readonly weekdays=weekdays;
  readonly clock=signal(new Date());
  readonly openNow=computed(()=>{const b=this.business();return !!b&&isBusinessOpen(b,this.clock());});
  get todayIso(){return tehranClock(new Date()).date;}
  readonly canConfirm=computed(()=>{
    const date=this.pickedDate();const time=this.pickedTime();const b=this.business();
    return !!b&&!!date&&this.dayKey(date)>=this.todayKey&&this.slots.includes(time)&&!this.slotTaken(time)&&(this.editing()||!!this.bookingService());
  });
  constructor(){
    const timer=setInterval(()=>this.clock.set(new Date()),60000);inject(DestroyRef).onDestroy(()=>clearInterval(timer));
    // Query parameters carry identity across list, details, dashboard actions and booking.
    effect(()=>{
      const params=this.routeParams();const b=this.business();
      untracked(()=>{
        this.resetBooking();this.detailTab.set(this.key==='reviews'?'reviews':this.key==='appointments'?'visits':'info');
        this.selectedVisit.set(null);this.cancelId.set(null);this.hoursExpanded.set(false);this.historyExpanded.set(false);this.rating.set(0);this.reviewText.reset();this.notice.set('');
        const service=Number(params.get('service'));this.selectedService.set(b?.services.some(s=>s.id===service)?service:null);
        if(this.key==='appointments'&&b){
          const visitId=Number(params.get('visit'));const visit=this.visitDays().find(v=>v.id===visitId);
          if(visit){this.selectedVisit.set(visit.id);if(visit.status==='active'){if(params.get('action')==='edit')this.editVisit(visit.id);if(params.get('action')==='cancel')this.cancelId.set(visit.id);}}
        }
      });
    });
  }
  resetBooking(){this.editId.set(null);this.bookingDate.reset();this.pickedDate.set(null);this.pickedTime.set('');this.bookingPreview.set(null);}
  slotTaken(time:string){const date=this.pickedDate();return !!date&&this.visitDays().some(v=>v.status==='active'&&v.id!==this.editId()&&isoDay(v.date)===isoDay(date)&&v.time===time);}
  chooseTime(time:string){if(this.slots.includes(time)&&!this.slotTaken(time)){this.pickedTime.set(time);this.notice.set('');}}
  confirmBooking(){
    const b=this.business(),date=this.pickedDate(),time=this.pickedTime(),id=this.editId();
    if(!b||!date||!this.canConfirm())return;
    if(id!==null){
      if(!this.visitDays().some(v=>v.id===id&&v.status==='active')){this.notice.set('این وقت دیگر قابل ویرایش نیست.');return;}
      previewVisits.update(items=>items.map(v=>v.businessId===b.id&&v.id===id&&v.status==='active'?{...v,date,time}:v));this.editId.set(null);
    }else{
      const service=this.bookingService();if(!service)return;
      previewVisits.update(items=>[...items,{id:allocateDemoId(),businessId:b.id,serviceId:service.id,serviceName:service.name,date,time,status:'active'}]);
    }
    this.bookingPreview.set({date,time});this.notice.set('وقت آزمایشی ثبت شد؛ رزرو واقعی انجام نشده است.');
  }
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
