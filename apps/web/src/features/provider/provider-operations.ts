import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { isoDay, parseDay, jalaliFormat } from '../design-preview/jalali-date';
import { customer, provider } from '../design-preview/preview-screens';
import { providerClients, providerVisits, ledger, bookingRequests } from '../design-preview/preview-state';

@Component({selector:'pertime-provider-operations',imports:[RouterLink,ReactiveFormsModule],templateUrl:'./provider-operations.html'})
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
  readonly upcomingVisits=computed(()=>this.clientVisits().filter(v=>v.nextDate>=this.todayIso).slice().sort((a,b)=>a.nextDate.localeCompare(b.nextDate)));
  readonly dashboardClients=computed(()=>this.clients().filter(c=>c.name.includes(this.query().trim())));
  readonly clients=providerClients;
  readonly clientVisits=providerVisits;
  readonly clientId=signal<number|null>(null);
  readonly nextDate=new FormControl('',{nonNullable:true});
  localDate(d:Date){return isoDay(d);}
  persianDate(value:string){if(!value)return 'تعیین نشده';const d=parseDay(value);return d?this.formatDate(d):'تاریخ نامعتبر';}
  clientLabel(id:number){return this.clients().find(c=>c.id===id)?.name??'مشتری نامشخص';}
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
