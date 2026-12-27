import {recurrenceClock,isRecurrenceUpcoming} from '../recurrence/domain/service-recurrence';
import { Component, DestroyRef, ElementRef, effect, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { OperationsApi, CustomerRecurring } from '../live/operations-api';
import { WorkspaceApi } from '../live/workspace-api';
import { isoDay, jalaliFormat, parseDay } from '../shared/domain/jalali-date';
import { ExploreBusiness, ExploreCategory, ExploreCursor, ExploreId, ExplorePage, exploreCursor, explorePath, mergeExploreBusinesses } from './domain/explore-model';

@Component({
 selector:'pertime-customer-explore',imports:[RouterLink],templateUrl:'./customer-explore.html',
 styleUrls:['./customer-connected.scss','./customer-explore.scss']
})
export class CustomerExplore {
 readonly savedInitially=input(false);
 private readonly api=inject(WorkspaceApi);
 private readonly operations=inject(OperationsApi);
 private readonly destroy=inject(DestroyRef);
 private readonly sentinel=viewChild<ElementRef<HTMLElement>>('sentinel');
 readonly local=signal(true);
 readonly initialized=signal(false);
 readonly query=signal('');
 readonly category=signal('');
 readonly savedOnly=signal(false);
 readonly rows=signal<ExploreBusiness[]>([]);
 readonly categories=signal<ExploreCategory[]>([]);
 readonly hasMore=signal(true);
 readonly loading=signal(true);
 readonly pageError=signal('');
 readonly actionError=signal('');
 readonly mutating=signal(false);
 readonly failedPhotos=signal<ReadonlySet<ExploreId>>(new Set());
 readonly nextDueByBusiness=signal<ReadonlyMap<string,{date:string;utc?:string|null}>|null>(null);
 readonly skeletons=[0,1,2,3,4,5];
 readonly number=new Intl.NumberFormat('fa-IR');
 private active=true;
 private generation=0;
 private cursor:ExploreCursor|null=null;
 private searchTimer:ReturnType<typeof setTimeout>|undefined;

 constructor(){
   this.destroy.onDestroy(()=>{this.active=false;this.generation++;clearTimeout(this.searchTimer);});
   effect(onCleanup=>{
     const node=this.sentinel()?.nativeElement;
     if(!node||!this.hasMore()||this.loading()||this.pageError()||!this.initialized()||typeof IntersectionObserver==='undefined')return;
     const observer=new IntersectionObserver(entries=>{
       if(entries.some(entry=>entry.isIntersecting))void this.loadMore();
     },{rootMargin:'240px 0px'});
     observer.observe(node);
     onCleanup(()=>observer.disconnect());
   });
   void this.initialize();
 }
 async initialize(){
   this.loading.set(true);this.pageError.set('');
   try {
     const status=await this.api.status();
     if(!this.active)return;
     this.local.set(status.workspace===true);
     this.savedOnly.set(this.savedInitially()&&!this.local());
     this.initialized.set(true);
     if(!this.local())void this.loadDue();
     this.reset();
   }catch{
     if(this.active){this.loading.set(false);this.pageError.set('دریافت اطلاعات ناموفق بود. دوباره تلاش کنید.');}
   }
 }
 private async loadDue(){
   // This is the existing consent-scoped member recurrence list, not the
   // business directory. Public rows never use or display these dates.
   try{
     const obligations=await this.operations.list<CustomerRecurring>('/customer/recurring');
     if(!this.active)return;
     const dates=new Map<string,{date:string;utc?:string|null}>(), now=new Date();
     for(const r of obligations){
       if(!isRecurrenceUpcoming(r.effectiveDue,r.effectiveDueAtUtc,now))continue;
       const old=dates.get(r.businessId);
       if(!old||(r.effectiveDueAtUtc??r.effectiveDue)<(old.utc??old.date))dates.set(r.businessId,{date:r.effectiveDue,utc:r.effectiveDueAtUtc});
     }
     this.nextDueByBusiness.set(dates);
   }catch{/* No fabricated date or label if the independent member due query fails. */}
 }
 nextDue(b:ExploreBusiness){
   const value=this.nextDueByBusiness()?.get(String(b.id));
   const day=value?parseDay(value.date):null;
   return day?(jalaliFormat.format(day)+' '+recurrenceClock(value?.utc)).trim():'موعد آینده ندارد';
 }
 photoUrl(id:ExploreId){return (this.local()?this.api:this.operations).businessPhotoUrl('customer',String(id));}
 photoFailed(id:ExploreId){this.failedPhotos.update(old=>new Set([...old,id]));}
 search(value:string){
   this.query.set(value);
   this.invalidate();
   this.searchTimer=setTimeout(()=>{if(this.active)void this.loadMore(true);},250);
 }
 filter(category:string,savedOnly=this.savedOnly()){
   this.category.set(category);this.savedOnly.set(savedOnly);this.reset();
 }
 private invalidate(){
   clearTimeout(this.searchTimer);this.searchTimer=undefined;
   this.generation++;this.cursor=null;this.rows.set([]);this.hasMore.set(true);this.loading.set(true);
   this.pageError.set('');this.actionError.set('');
 }
 reset(){this.invalidate();void this.loadMore(true);}
 retry(){if(this.initialized()){this.pageError.set('');void this.loadMore();}else void this.initialize();}
 async loadMore(reset=false){
   if(!this.active||!this.initialized()||(!reset&&this.loading())||!this.hasMore()||this.pageError())return;
   const generation=this.generation;
   this.loading.set(true);
   try{
     const path=explorePath(this.query(),this.category(),this.savedOnly(),this.cursor);
     const page=await (this.local()?this.api:this.operations).get<ExplorePage>(path);
     if(!this.active||generation!==this.generation)return;
     const next=exploreCursor(page);
     if(page.hasMore&&(!next||(this.cursor&&String(this.cursor.id)===String(next.id)&&this.cursor.isMember===next.isMember)))throw new Error('Invalid continuation');
     this.rows.update(old=>mergeExploreBusinesses(old,page.items));
     this.cursor=next;this.hasMore.set(page.hasMore);
     this.categories.set(page.categories);
   }catch{
     if(this.active&&generation===this.generation)this.pageError.set('بارگذاری کسب‌وکارها ناموفق بود. دوباره تلاش کنید.');
   }finally{
     if(this.active&&generation===this.generation)this.loading.set(false);
   }
 }
 async toggleSaved(b:ExploreBusiness){
   if(this.local()||!b.isMember||this.mutating())return;
   this.mutating.set(true);this.actionError.set('');
   try{
     await this.operations.post('/customer/businesses/'+encodeURIComponent(String(b.id))+'/saved',{saved:!b.isSaved});
     if(!this.active)return;
     if(this.savedOnly())this.reset();
     else this.rows.update(rows=>rows.map(row=>row.id===b.id?{...row,isSaved:!b.isSaved}:row));
   }catch{if(this.active)this.actionError.set('ذخیره نشان کسب‌وکار ناموفق بود.');}
   finally{if(this.active)this.mutating.set(false);}
 }
 async toggleReminder(b:ExploreBusiness){
   if(!b.isMember||this.mutating())return;
   this.mutating.set(true);this.actionError.set('');
   try{
     const path='/customer/businesses/'+encodeURIComponent(String(b.id))+(this.local()?'/enabled':'/reminder-enabled');
     await (this.local()?this.api:this.operations).post(path,{enabled:b.isMuted});
     if(this.active)this.rows.update(rows=>rows.map(row=>row.id===b.id?{...row,isMuted:!b.isMuted}:row));
   }catch{if(this.active)this.actionError.set('ذخیره وضعیت یادآوری ناموفق بود. دوباره تلاش کنید.');}
   finally{if(this.active)this.mutating.set(false);}
 }
}
