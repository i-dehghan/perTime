import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { customer, provider } from '../design-preview/preview-screens';
import { previewTickets, previewReminder, providerClients, businessDraft, customerCategory, chatThreads, customerDraft, savedCategories, allocateDemoId } from '../design-preview/preview-state';

@Component({selector:'pertime-preview-profile',imports:[RouterLink,ReactiveFormsModule],templateUrl:'./preview-profile.html'})
export class PreviewProfile {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly contact=signal(this.route.snapshot.queryParamMap.get('contact') || 'مخاطب نمونه ۱');
  readonly messages=computed(()=>chatThreads()[this.role+':'+this.contact()]??[]);
  readonly notice=signal('');
  readonly saved=computed(()=>savedCategories().includes(customerCategory()));
  readonly profileName=computed(()=>{const data=this.role==='provider'?businessDraft():customerDraft();return [data['نام'],data['نام خانوادگی']].filter(Boolean).join(' ')||'کاربر نمونه';});
  readonly profilePanel=signal<'menu'|'reminders'|'support'>('menu');
  readonly reminderEnabled=new FormControl(previewReminder().enabled,{nonNullable:true});
  readonly reminderDays=new FormControl(previewReminder().days,{nonNullable:true});
  readonly tickets=previewTickets;
  readonly ticketSubject=new FormControl('',{nonNullable:true});
  readonly ticketBody=new FormControl('',{nonNullable:true});
  readonly ticketReply=new FormControl('',{nonNullable:true});
  readonly openTicket=signal<number|null>(null);
  readonly activeTicket=computed(()=>this.tickets().find(t=>t.id===this.openTicket()));
  saveReminder(){const days=this.reminderDays.value;if(!Number.isInteger(days)||days<1||days>30)return;previewReminder.set({enabled:this.reminderEnabled.value,days});this.save();}
  createTicket(){const subject=this.ticketSubject.value.trim(),body=this.ticketBody.value.trim();if(!subject||!body)return;const id=allocateDemoId();this.tickets.update(items=>[...items,{id,subject,messages:[body]}]);this.openTicket.set(id);this.ticketSubject.reset();this.ticketBody.reset();}
  replyTicket(){const id=this.openTicket(),reply=this.ticketReply.value.trim();if(id===null||!reply)return;this.tickets.update(items=>items.map(t=>t.id===id?{...t,messages:[...t.messages,reply]}:t));this.ticketReply.reset();}
  readonly sampleReviews=[{id:1,name:'کاربر نمونه ۱',stars:5,comment:'از خدمات راضی بودم.'},{id:2,name:'کاربر نمونه ۲',stars:4,comment:'برخورد مناسب بود.'}];
  readonly clients=providerClients;
  readonly money=(n:number)=>new Intl.NumberFormat('fa-IR').format(n);
  readonly providerProfilePanel=signal<'menu'|'reviews'>('menu');
  save(){this.notice.set('تغییرات فقط در پیش‌نمایش ثبت شدند و به سرور ارسال نشدند.');}
}
