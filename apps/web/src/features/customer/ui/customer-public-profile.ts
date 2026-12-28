import {Component,DestroyRef,effect,inject,signal} from '@angular/core';
import {ActivatedRoute,RouterLink} from '@angular/router';
import {CUSTOMER_PORT} from '../infrastructure/http-customer-port';
import {CustomerUseCases} from '../application/customer-use-cases';
import {RELATIONSHIP_PORT} from '../../relationships/infrastructure/http-relationship-port';
import {RelationshipUseCases} from '../../relationships/application/relationship-use-cases';
import {BookingRealtime} from '../../bookings/infrastructure/booking-realtime';
import {MobilePageHeader} from '../../shared/ui/mobile-page-header';
import {membershipStatus,type ExploreBusiness} from '../domain/explore-model';

@Component({
 selector:'pertime-public-business-profile',imports:[RouterLink,MobilePageHeader],
 templateUrl:'./customer-public-profile.html',styleUrl:'./customer-public-profile.scss'
})
export class CustomerPublicProfile {
 private readonly customer=new CustomerUseCases(inject(CUSTOMER_PORT));
 private readonly relationships=new RelationshipUseCases(inject(RELATIONSHIP_PORT));
 private readonly route=inject(ActivatedRoute);
 readonly business=signal<ExploreBusiness|null>(null);
 readonly busy=signal(false);
 readonly error=signal('');
 readonly notice=signal('');
 readonly confirming=signal(false);
 readonly local=signal(false);
 readonly membershipStatus=membershipStatus;
 private readonly id=this.route.snapshot.queryParamMap.get('business')??'';
 private active=true;
 private readonly realtimePending=signal(false);
 constructor(){
   const unsubscribe=inject(BookingRealtime).subscribe('customer',event=>{
     if(event==='membership.changed'||event==='sync')this.realtimePending.set(true);
   });
   inject(DestroyRef).onDestroy(()=>{this.active=false;unsubscribe();});
   effect(()=>{if(this.realtimePending()&&!this.busy())queueMicrotask(()=>void this.refreshRealtime());});
   void this.load();
 }
 private async refreshRealtime(){
   if(!this.active||this.busy()||!this.realtimePending())return;
   this.realtimePending.set(false);
   if(!this.business())return;
   this.busy.set(true);
   try{const b=await this.customer.publicProfile(this.local(),this.id);if(this.active)this.business.set(b);}
   catch{/* Keep last authorized read model until explicit retry or another hint. */}
   finally{if(this.active)this.busy.set(false);}
 }
 async load(){
   if(this.busy())return;
   this.busy.set(true);this.error.set('');
   try{
     if(!this.id)throw new Error('Missing business');
     this.local.set((await this.customer.status()).workspace===true);
     const profile=await this.customer.publicProfile(this.local(),this.id);
     if(this.active)this.business.set(profile);
   }catch{if(this.active)this.error.set('پروفایل کسب‌وکار در دسترس نیست. دوباره تلاش کنید.');}
   finally{if(this.active)this.busy.set(false);}
 }
 async request(){
   const b=this.business();if(!b||b.isMember||b.membershipState||!this.confirming()||this.busy())return;
   this.busy.set(true);this.error.set('');this.notice.set('');
   try{
     await this.relationships.requestMembership(this.local(),this.id);
     if(!this.active)return;
     // Reload authoritative state: replay may identify an existing provider invitation.
     this.business.set(await this.customer.publicProfile(this.local(),this.id));
     if(this.active){this.notice.set('درخواست ارتباط ثبت شد. وضعیت آن را در همین صفحه یا درخواست‌های عضویت ببینید.');this.confirming.set(false);}
   }catch{if(this.active)this.error.set('ثبت درخواست ناموفق بود. وضعیت عضویت را به‌روزرسانی کنید.');}
   finally{if(this.active)this.busy.set(false);}
 }
}
