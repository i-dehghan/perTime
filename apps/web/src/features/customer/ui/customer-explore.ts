import {recurrenceClock,isRecurrenceUpcoming} from '../../recurrence/domain/service-recurrence';
import { Component, DestroyRef, ElementRef, effect, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BookingRealtime } from '../../bookings/infrastructure/booking-realtime';
import { RELATIONSHIP_PORT } from '../../relationships/infrastructure/http-relationship-port';
import { CUSTOMER_PORT } from '../infrastructure/http-customer-port';
import { CustomerUseCases } from '../application/customer-use-cases';
import { isoDay, jalaliFormat, parseDay } from '../../shared/domain/jalali-date';
import { ExploreBusiness, ExploreCategory, ExploreCursor, ExploreId, mergeExploreBusinesses,membershipStatus } from '../domain/explore-model';

@Component({
 selector:'pertime-customer-explore',imports:[RouterLink],templateUrl:'./customer-explore.html',
 styleUrls:['./customer-connected.scss','./customer-explore.scss']
})
export class CustomerExplore {
 readonly savedInitially=input(false);
 private readonly api=inject(CUSTOMER_PORT);
 private readonly relationships=inject(RELATIONSHIP_PORT);
 private readonly useCases=new CustomerUseCases(this.api);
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
 readonly membershipStatus=membershipStatus;
 readonly skeletons=[0,1,2,3,4,5];
 readonly number=new Intl.NumberFormat('fa-IR');
 private active=true;
 private readonly membershipPending=signal(false);
 private membershipForce=false;
 private membershipRefreshing=false;
 private membershipSignature:string|null=null;
 private generation=0;
 private cursor:ExploreCursor|null=null;
 private searchTimer:ReturnType<typeof setTimeout>|undefined;

 constructor(){
   const unsubscribe=inject(BookingRealtime).subscribe('customer',event=>{
     if(event==='membership.changed')this.membershipForce=true;
     if(event==='membership.changed'||event==='sync')this.membershipPending.set(true);
   });
   this.destroy.onDestroy(()=>{this.active=false;this.generation++;clearTimeout(this.searchTimer);unsubscribe();});
   effect(()=>{if(this.membershipPending()&&this.initialized()&&!this.loading()&&!this.mutating())queueMicrotask(()=>void this.refreshMembership());});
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
 private async refreshMembership(){
   if(!this.active||!this.initialized()||this.loading()||this.mutating()||this.membershipRefreshing||!this.membershipPending())return;
   this.membershipRefreshing=true;this.membershipPending.set(false);
   const force=this.membershipForce;this.membershipForce=false;
   try{
     const rows=await this.relationships.customerRequests(this.local());
     if(!this.active)return;
     const states=new Map(rows.map(r=>[String(r.businessId),r]));
     const signature=JSON.stringify(rows.map(r=>[String(r.businessId),r.state,r.direction]).sort((a,b)=>String(a[0]).localeCompare(String(b[0]))));
     const changed=this.membershipSignature!==null&&this.membershipSignature!==signature;
     const visibleChanged=this.rows().some(b=>{
       const request=states.get(String(b.id));
       return (b.membershipState??null)!==(request?.state??null)||(b.direction??null)!==(request?.direction??null);
     });
     this.membershipSignature=signature;
     // Periodic sync does not reset pagination unless a membership changed.
     if(force||changed||visibleChanged){if(!this.local())void this.loadDue();this.reset();}
   }catch{/* A failed read does not replace the authorized directory. */}
   finally{this.membershipRefreshing=false;if(this.active&&this.membershipPending())queueMicrotask(()=>void this.refreshMembership());}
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
     const dates=await this.useCases.upcomingByBusiness(new Date());
     if(!this.active)return;
     this.nextDueByBusiness.set(dates);
   }catch{/* No fabricated date or label if the independent member due query fails. */}
 }
 nextDue(b:ExploreBusiness){
   const value=this.nextDueByBusiness()?.get(String(b.id));
   const day=value?parseDay(value.date):null;
   return day?(jalaliFormat.format(day)+' '+recurrenceClock(value?.utc)).trim():'موعد آینده ندارد';
 }
 photoUrl(id:ExploreId){return this.api.photoUrl(this.local(),id);}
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
     const page=await this.useCases.explore(this.local(),this.query(),this.category(),this.savedOnly(),this.cursor);
     if(!this.active||generation!==this.generation)return;
     // Merge again against current displayed rows in case a user toggled a row during paging.
     this.rows.update(rows=>mergeExploreBusinesses(rows,page.items));
     this.cursor=page.next;this.hasMore.set(page.hasMore);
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
     await this.api.setSaved(b.id,!b.isSaved);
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
     await this.api.setReminder(this.local(),b.id,b.isMuted);
     if(this.active)this.rows.update(rows=>rows.map(row=>row.id===b.id?{...row,isMuted:!b.isMuted}:row));
   }catch{if(this.active)this.actionError.set('ذخیره وضعیت یادآوری ناموفق بود. دوباره تلاش کنید.');}
   finally{if(this.active)this.mutating.set(false);}
 }
}
