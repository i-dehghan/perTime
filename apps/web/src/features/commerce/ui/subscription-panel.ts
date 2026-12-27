import { Component, inject, input, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { COMMERCE_PORT } from '../infrastructure/http-commerce-port';
import { CommerceUseCases } from '../application/commerce-use-cases';
import type { Plan,Subscription,Business,SandboxCheckout } from '../domain/commerce';

@Component({
 selector:'pertime-subscription-panel',imports:[RouterLink],templateUrl:'./subscription-panel.html',
 styles:[`:host{display:block;color:inherit}.subscription{display:grid;gap:12px;padding:12px}article,form{display:grid;gap:10px;border:1px solid #71829a;border-radius:12px;padding:12px}label{display:grid;gap:5px}input,select,button{font:inherit;color:inherit;background:transparent;border:1px solid #71829a;border-radius:8px;padding:8px}button:disabled{opacity:.5}p{margin:0}p[role=alert]{color:#e06757}`]
})
export class SubscriptionPanel implements OnInit{
  readonly embedded=input(false);
  readonly role=input<'admin'|'provider'>('provider');
  private readonly route=inject(ActivatedRoute);
  private readonly router=inject(Router);
  private readonly port=inject(COMMERCE_PORT);
  private readonly useCases=new CommerceUseCases(this.port);
  readonly plans=signal<Plan[]>([]);
  readonly businesses=signal<Business[]>([]);
  readonly business=signal('');
  readonly history=signal<Subscription[]>([]);
  readonly busy=signal(false);
  readonly error=signal('');
  readonly success=signal('');
  readonly editId=signal<string|null>(null);
  readonly name=signal('');
  readonly duration=signal('');
  readonly price=signal('');
  readonly active=signal(true);
  readonly selectedPlan=signal('');
  readonly sandboxEnabled=signal(false);
  readonly purchaseRequest=signal<{id:string;planId:string}|null>(null);
  readonly paymentResult=signal<SandboxCheckout|null>(null);
  readonly requestId=signal<string|null>(null);
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly states:Record<string,string>={active:'فعال',scheduled:'در انتظار شروع',expired:'منقضی'};
  ngOnInit(){void this.load();}
  format(value:string){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeZone:'Asia/Tehran'}).format(new Date(value));}
  async load(){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    try{
      const view=await this.useCases.open(this.role(),this.business()||this.route.snapshot.queryParamMap.get('businessId'),true);
      this.plans.set(view.plans);this.businesses.set(view.businesses);this.sandboxEnabled.set(view.sandboxEnabled);this.business.set(view.business);
      await this.refreshHistory();
      const returned=this.route.snapshot.queryParamMap.get('paymentId');
      if(this.sandboxEnabled()&&returned){
        try{this.paymentResult.set(await this.useCases.returned(returned,this.business(),'subscription'));
        }catch{this.paymentResult.set(null);}
      }
    }catch{this.error.set('دریافت اطلاعات اشتراک ناموفق بود.');}
    finally{this.busy.set(false);}
  }
  async chooseBusiness(value:string){
    if(this.busy()||this.requestId()||this.purchaseRequest())return;
    this.business.set(value);this.selectedPlan.set('');this.busy.set(true);this.error.set('');
    try{await this.refreshHistory();}catch{this.error.set('دریافت سابقه اشتراک ناموفق بود.');}finally{this.busy.set(false);}
  }
  private async refreshHistory(){
    const business=this.business();this.history.set(business?await this.port.subscriptions(this.role(),business):[]);
  }
  edit(p:Plan){this.editId.set(p.id);this.name.set(p.name);this.duration.set(String(p.durationDays));this.price.set(String(p.priceRial));this.active.set(p.isActive);}
  reset(){this.editId.set(null);this.name.set('');this.duration.set('');this.price.set('');this.active.set(true);}
  async savePlan(){
    if(this.role()!=='admin'||this.busy())return;
    const durationDays=Number(this.duration()),priceRial=Number(this.price());
    if(!this.name().trim()||!this.price().trim()||!Number.isSafeInteger(priceRial)||priceRial<0||!Number.isInteger(durationDays)||durationDays<1||durationDays>3650)return;
    const id=this.editId();this.busy.set(true);this.error.set('');this.success.set('');
    try{
      await this.port.savePlan(id,{name:this.name().trim(),durationDays,priceRial,isActive:this.active()});
      this.plans.set(await this.port.plans('admin'));this.reset();this.success.set('پلن ذخیره شد.');
    }catch{this.error.set('ذخیره پلن ناموفق بود؛ نام، مبلغ و مدت را بررسی کنید.');}finally{this.busy.set(false);}
  }
  async purchase(plan:Plan){
    if(!this.sandboxEnabled()||this.role()!=='provider'||this.busy()||!this.business()||!plan.isActive||plan.priceRial<=0)return;
    const existing=this.purchaseRequest();
    if(existing&&existing.planId!==plan.id)return;
    const requestId=existing?.id??crypto.randomUUID();this.purchaseRequest.set({id:requestId,planId:plan.id});
    this.busy.set(true);this.error.set('');
    try{const result=await this.useCases.startCheckout(this.business(),{purpose:'subscription',planId:plan.id,requestId});
      await this.router.navigate(['/provider/payment-checkout',result.intentId]);}
    catch{this.error.set('ورود به درگاه ناموفق بود؛ برای تکرار همان درخواست دوباره تلاش کنید.');}
    finally{this.busy.set(false);}
  }
  async grant(){
    if(this.role()!=='admin'||this.busy()||!this.selectedPlan()||!this.business())return;
    const id=this.requestId()??crypto.randomUUID();this.requestId.set(id);
    this.busy.set(true);this.error.set('');this.success.set('');
    try{
      await this.port.grant(this.business(),this.selectedPlan(),id);
      await this.refreshHistory();this.requestId.set(null);this.selectedPlan.set('');this.success.set('اشتراک دستی ثبت شد؛ هیچ پرداختی انجام نشده است.');
    }catch{this.error.set('نتیجه ثبت اشتراک مشخص نیست یا ثبت ناموفق بود. برای تکرار همین درخواست، دوباره تلاش کنید.');}
    finally{this.busy.set(false);}
  }
}
