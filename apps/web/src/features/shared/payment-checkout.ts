import { Component,inject,signal,OnInit } from '@angular/core';
import { ActivatedRoute,Router,RouterLink } from '@angular/router';
import { OperationsApi,SandboxCheckout } from '../live/operations-api';

@Component({
 selector:'pertime-payment-checkout',imports:[RouterLink],
 template:`
 <main dir="rtl" class="checkout">
   <h1>{{checkout()?'درگاه پرداخت تستی پرتایم':'پرداخت'}}</h1>
   @if(checkout()){<p class="warning">این درگاه آزمایشی است؛ اطلاعات بانکی یا پول واقعی دریافت نمی‌شود.</p>}
   @if(error()){<p role="alert">{{error()}}</p>}
   @if(busy()){<p role="status">در حال بررسی پرداخت…</p>}
   @if(checkout();as c){
     <section><p>پذیرنده: {{c.businessName}}</p><p>{{c.purpose==='wallet'?'شارژ کیف پول':c.planName}}</p>
       <strong>{{money(c.amountRial)}} ریال</strong>
       @if(c.state==='settled'){<p role="status">پرداخت تستی موفق</p><button type="button" (click)="returnToPanel(c)">بازگشت به پرتایم</button>}
       @else if(c.state==='failed'){<p role="status">پرداخت تستی ناموفق</p><button type="button" (click)="returnToPanel(c)">بازگشت به پرتایم</button>}
       @else if(c.gatewayState==='paid'){<button type="button" [disabled]="busy()" (click)="decide('paid')">تلاش مجدد برای تأیید پرداخت</button>}
       @else{<button class="primary" type="button" [disabled]="busy()" (click)="decide('paid')">تأیید پرداخت</button>
       <button class="cancel" type="button" [disabled]="busy()" (click)="decide('failed')">انصراف / پرداخت ناموفق</button>}
     </section>
   }@else if(!busy()){<a routerLink="/provider/wallet">بازگشت به کیف پول</a>}
 </main>`,
 styles:[`:host{display:block;min-height:100svh;background:#f3f7f7;color:#1c263e}.checkout{max-width:480px;margin:auto;padding:32px 18px;display:grid;gap:16px;box-sizing:border-box}.checkout h1{font-size:20px}.warning{background:#fff4dc;border:1px solid #efcc86;padding:14px;border-radius:12px}.checkout section{display:grid;gap:14px;background:white;border-radius:18px;padding:24px;box-shadow:0 12px 40px #1c263e12}.checkout strong{font-size:26px}.checkout button{font:inherit;border:1px solid #b8c5cc;padding:14px;border-radius:12px;background:white;color:#1c263e;cursor:pointer}.checkout button.primary{background:#087f7a;color:white;border-color:#087f7a}.checkout button.cancel{color:#95382f;border-color:#ddb2ab}.checkout button:disabled{opacity:.5}.checkout p{margin:0}.checkout p[role=alert]{color:#a52a24}`]
})
export class PaymentCheckout implements OnInit{
  private readonly api=inject(OperationsApi);private readonly route=inject(ActivatedRoute);private readonly router=inject(Router);
  readonly checkout=signal<SandboxCheckout|null>(null);readonly busy=signal(false);readonly error=signal('');
  private readonly intentId=this.route.snapshot.paramMap.get('intentId')??'';
  private readonly number=new Intl.NumberFormat('fa-IR');
  money(value:string){return this.number.format(BigInt(value));}
  ngOnInit(){void this.load();}
  async load(){
    this.busy.set(true);this.error.set('');this.checkout.set(null);
    try{this.checkout.set(await this.api.get<SandboxCheckout>('/provider/payment-checkout/'+encodeURIComponent(this.intentId)));}
    catch{this.error.set('درگاه تستی فعال نیست یا دسترسی به این پرداخت ندارید.');}finally{this.busy.set(false);}
  }
  async decide(decision:'paid'|'failed'){
    if(this.busy()||!this.checkout())return;
    this.busy.set(true);this.error.set('');
    try{const result=await this.api.post<SandboxCheckout>('/provider/payment-checkout/'+encodeURIComponent(this.intentId)+'/decision',{decision});
      this.checkout.set(result);if(result.state==='settled'||result.state==='failed')await this.returnToPanel(result);
    }catch{this.busy.set(false);await this.load();if(this.checkout()&&this.checkout()?.state==='bound')this.error.set('نتیجه پرداخت قطعی نیست؛ وضعیت را دوباره بررسی کنید.');}
    finally{this.busy.set(false);}
  }
  async returnToPanel(c:SandboxCheckout){
    await this.router.navigate([c.purpose==='wallet'?'/provider/wallet':'/provider/subscriptions'],{queryParams:{businessId:c.businessId,paymentId:c.intentId}});
  }
}
