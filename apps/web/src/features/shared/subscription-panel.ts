import { Component, inject, input, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IdentityApi } from '../access/identity-api';
import { OperationsApi, SandboxCheckout } from '../live/operations-api';

interface Plan {id:string;name:string;durationDays:number;priceRial:number;isActive:boolean}
interface Subscription {id:string;planId:string;planName:string;durationDays:number;priceRial:number;startsUtc:string;endsUtc:string;state:string;source:string}
interface Business {id:string;name:string}

@Component({
 selector:'pertime-subscription-panel',imports:[RouterLink],templateUrl:'./subscription-panel.html',
 styles:[`:host{display:block;color:inherit}.subscription{display:grid;gap:12px;padding:12px}article,form{display:grid;gap:10px;border:1px solid #71829a;border-radius:12px;padding:12px}label{display:grid;gap:5px}input,select,button{font:inherit;color:inherit;background:transparent;border:1px solid #71829a;border-radius:8px;padding:8px}button:disabled{opacity:.5}p{margin:0}p[role=alert]{color:#e06757}`]
})
export class SubscriptionPanel implements OnInit{
  readonly embedded=input(false);
  readonly role=input<'admin'|'provider'>('provider');
  private readonly route=inject(ActivatedRoute);
  private readonly router=inject(Router);
  private readonly identity=inject(IdentityApi);
  private readonly api=inject(OperationsApi);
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
      const role=this.role();if((await this.identity.me()).role!==role)throw new Error('Invalid role');
      const [plans,businesses]=await Promise.all([
        this.api.get<Plan[]>('/'+role+'/plans'),
        role==='admin'?this.api.get<Business[]>('/admin/subscription-businesses'):this.api.list<Business>('/provider/businesses')
      ]);
      this.plans.set(plans);this.businesses.set(businesses);
      this.sandboxEnabled.set(role==='provider'&&(await this.api.get<{sandboxEnabled:boolean}>('/provider/payment-capabilities')).sandboxEnabled);
      const requested=this.business()||this.route.snapshot.queryParamMap.get('businessId');
      if(businesses.some(b=>b.id===requested))this.business.set(requested!);
      else this.business.set(businesses.length===1?businesses[0].id:'');
      await this.refreshHistory();
      const returned=this.route.snapshot.queryParamMap.get('paymentId');
      if(this.sandboxEnabled()&&returned){
        try{const item=await this.api.get<SandboxCheckout>('/provider/payment-checkout/'+encodeURIComponent(returned));
          this.paymentResult.set(item.businessId===this.business()&&item.purpose==='subscription'?item:null);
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
    const business=this.business();this.history.set(business?await this.api.get<Subscription[]>('/'+this.role()+'/businesses/'+encodeURIComponent(business)+'/subscriptions'):[]);
  }
  edit(p:Plan){this.editId.set(p.id);this.name.set(p.name);this.duration.set(String(p.durationDays));this.price.set(String(p.priceRial));this.active.set(p.isActive);}
  reset(){this.editId.set(null);this.name.set('');this.duration.set('');this.price.set('');this.active.set(true);}
  async savePlan(){
    if(this.role()!=='admin'||this.busy())return;
    const durationDays=Number(this.duration()),priceRial=Number(this.price());
    if(!this.name().trim()||!this.price().trim()||!Number.isSafeInteger(priceRial)||priceRial<0||!Number.isInteger(durationDays)||durationDays<1||durationDays>3650)return;
    const id=this.editId();this.busy.set(true);this.error.set('');this.success.set('');
    try{
      await this.api.post('/admin/plans'+(id?'/'+encodeURIComponent(id):''),{name:this.name().trim(),durationDays,priceRial,isActive:this.active()});
      this.plans.set(await this.api.get<Plan[]>('/admin/plans'));this.reset();this.success.set('پلن ذخیره شد.');
    }catch{this.error.set('ذخیره پلن ناموفق بود؛ نام، مبلغ و مدت را بررسی کنید.');}finally{this.busy.set(false);}
  }
  async purchase(plan:Plan){
    if(!this.sandboxEnabled()||this.role()!=='provider'||this.busy()||!this.business()||!plan.isActive||plan.priceRial<=0)return;
    const existing=this.purchaseRequest();
    if(existing&&existing.planId!==plan.id)return;
    const requestId=existing?.id??crypto.randomUUID();this.purchaseRequest.set({id:requestId,planId:plan.id});
    this.busy.set(true);this.error.set('');
    try{const result=await this.api.post<{intentId:string}>('/provider/businesses/'+encodeURIComponent(this.business())+'/payment-checkout',{purpose:'subscription',planId:plan.id,requestId});
      await this.router.navigate(['/provider/payment-checkout',result.intentId]);}
    catch{this.error.set('ورود به درگاه ناموفق بود؛ برای تکرار همان درخواست دوباره تلاش کنید.');}
    finally{this.busy.set(false);}
  }
  async grant(){
    if(this.role()!=='admin'||this.busy()||!this.selectedPlan()||!this.business())return;
    const id=this.requestId()??crypto.randomUUID();this.requestId.set(id);
    this.busy.set(true);this.error.set('');this.success.set('');
    try{
      await this.api.post('/admin/businesses/'+encodeURIComponent(this.business())+'/subscriptions',{planId:this.selectedPlan(),requestId:id});
      await this.refreshHistory();this.requestId.set(null);this.selectedPlan.set('');this.success.set('اشتراک دستی ثبت شد؛ هیچ پرداختی انجام نشده است.');
    }catch{this.error.set('نتیجه ثبت اشتراک مشخص نیست یا ثبت ناموفق بود. برای تکرار همین درخواست، دوباره تلاش کنید.');}
    finally{this.busy.set(false);}
  }
}
