import { Component, inject, input, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IdentityApi } from '../access/identity-api';
import { OperationsApi, SandboxCheckout } from '../live/operations-api';
import { MobilePageHeader } from './mobile-page-header';

interface WalletMovement {id:string;sequence:number;kind:string;amountRial:string;balanceAfterRial:string;createdUtc:string}
interface SmsDelivery {id:string;localId:string;state:string;chargeRial:string;providerMessageId:string|null;createdUtc:string;lastStatusCheckUtc?:string|null;lastStatusCode?:number|null}
interface Wallet {balanceRial:string;availableRial:string;reservedRial:string;entries:WalletMovement[];deliveries:SmsDelivery[]}
interface Payment {id:string;purpose:string;gateway:string;amountRial:string;state:string;createdUtc:string;settledUtc:string|null}
interface Tariff {amountRial:string;createdUtc:string}
interface Business {id:string;name:string}
@Component({selector:'pertime-wallet-panel',imports:[RouterLink,MobilePageHeader],templateUrl:'./wallet-panel.html',
 styles:[`:host{display:block;color:inherit}section{display:grid;gap:12px;padding:12px}article{display:grid;gap:8px;border:1px solid #71829a;border-radius:12px;padding:14px}select,button,input{font:inherit;color:inherit;background:transparent;border:1px solid #71829a;border-radius:8px;padding:8px}p{margin:0}p[role=alert]{color:#e06757}
.wallet-mobile{max-width:400px;margin:auto;padding:0 16px 30px;background:#fff;color:#27262c;box-sizing:border-box;min-height:100svh}
.wallet-mobile>pertime-mobile-page-header{margin-inline:-16px}
.wallet-mobile h1,.wallet-mobile h2{margin:0;font-size:15px}
.wallet-mobile>p,.wallet-mobile article p,.wallet-mobile article span{font-size:12px;line-height:1.75;color:#777}
.wallet-mobile article{border:0;background:#f8f8f8;border-radius:16px;padding:14px}
.wallet-mobile .credit-balance{text-align:center;background:#f5f5f5}
.wallet-mobile .credit-balance h2{font-size:26px;font-weight:750;color:#27262c;margin-block:8px}
.wallet-mobile .tariff{background:#e8f7f6;color:#087e80}
.wallet-mobile :is(select,input,button){min-height:44px;border-radius:16px;border-color:#ddd;box-sizing:border-box;max-width:100%}
.wallet-mobile label{display:grid;gap:6px;min-width:0;font-size:13px;color:#68686c}
.wallet-mobile select,.wallet-mobile input{width:100%;min-width:0;background:white}
.wallet-mobile .payment-action{background:#1c263e;color:#fff;border:0}
.wallet-mobile .transaction-card[data-kind=credit]{background:#e6f4e3;color:#4b6f3a}
.wallet-mobile .transaction-card[data-kind=debit]{background:#fce7e6;color:#ac4846}
.wallet-mobile .transaction-card strong{font-size:13px}
`]})
export class WalletPanel implements OnInit{
  readonly role=input<'admin'|'provider'>('provider');
  readonly embedded=input(false);
  private readonly route=inject(ActivatedRoute);
  private readonly router=inject(Router);
  private readonly identity=inject(IdentityApi);
  private readonly api=inject(OperationsApi);
  readonly businesses=signal<Business[]>([]);
  readonly business=signal('');
  readonly wallet=signal<Wallet|null>(null);
  readonly payments=signal<Payment[]>([]);
  readonly tariff=signal<Tariff|null>(null);
  readonly tariffInput=signal('');
  readonly tariffSaved=signal(false);
  readonly busy=signal(false);
  readonly error=signal('');
  readonly page=signal(1);
  readonly sandboxEnabled=signal(false);
  readonly amount=signal('');
  readonly checkoutRequest=signal<string|null>(null);
  readonly paymentResult=signal<SandboxCheckout|null>(null);
  readonly number=new Intl.NumberFormat('fa-IR');
  ngOnInit(){void this.load();}
  deliveryLabel(state:string){return state==='accepted'?'پذیرش تأییدشده سرویس پیامک':state==='unknown'?'وضعیت نامشخص؛ نیازمند پیگیری':'در انتظار نتیجه پذیرش';}
  statusLabel(code:number|null|undefined){switch(code){case 4:case 5:return 'ارسال به مخابرات';case 10:return 'رسیده به گیرنده';case 1:case 2:return 'در صف یا زمان‌بندی‌شده';case 100:return 'شناسه تأیید نشد';case 6:case 11:return 'عدم تحویل؛ نیازمند پیگیری';default:return 'نتیجه قطعی دریافت نشد';}}
  paymentLabel(state:string){return state==='failed'?'پرداخت ناموفق':state==='settled'?'پرداخت تأییدشده':state==='bound'?'در انتظار تأیید درگاه':'درخواست ثبت‌شده';}
  money(value:string){return this.number.format(BigInt(value));}
  format(value:string){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeZone:'Asia/Tehran'}).format(new Date(value));}
  async load(){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');this.wallet.set(null);this.payments.set([]);
    try{
      const role=this.role();if((await this.identity.me()).role!==role)throw new Error('Role mismatch');
      const businesses=role==='admin'?await this.api.get<Business[]>('/admin/subscription-businesses'):await this.api.list<Business>('/provider/businesses');
      this.businesses.set(businesses);
      this.sandboxEnabled.set(role==='provider'&&(await this.api.get<{sandboxEnabled:boolean}>('/provider/payment-capabilities')).sandboxEnabled);
      const tariff=await this.api.get<{tariff:Tariff|null}>('/'+role+'/sms-tariff');
      this.tariff.set(tariff.tariff);this.tariffInput.set(tariff.tariff?.amountRial??'');
      const req=this.business()||this.route.snapshot.queryParamMap.get('businessId');
      this.business.set(businesses.some(b=>b.id===req)?req!:businesses.length===1?businesses[0].id:'');
      await this.refresh();
      const returned=this.route.snapshot.queryParamMap.get('paymentId');
      if(this.sandboxEnabled()&&returned){
        try{const item=await this.api.get<SandboxCheckout>('/provider/payment-checkout/'+encodeURIComponent(returned));
          this.paymentResult.set(item.businessId===this.business()&&item.purpose==='wallet'?item:null);
        }catch{this.paymentResult.set(null);}
      }
    }catch{this.error.set('دریافت اطلاعات کیف پول ناموفق بود.');}finally{this.busy.set(false);}
  }
  async saveTariff(){
    if(this.busy()||this.role()!=='admin')return;
    const value=this.tariffInput().trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d.charCodeAt(0)>=1776?1776:1632)));
    this.tariffSaved.set(false);this.error.set('');
    if(!/^[0-9]{1,19}$/.test(value)||BigInt(value)<=0n||BigInt(value)>9223372036854775807n){this.error.set('تعرفه باید مبلغ صحیح و مثبت به ریال باشد.');return;}
    this.busy.set(true);
    try{const response=await this.api.post<{tariff:Tariff}>('/admin/sms-tariff',{amountRial:value});
      this.tariff.set(response.tariff);this.tariffInput.set(response.tariff.amountRial);this.tariffSaved.set(true);
    }catch{this.error.set('ذخیره تعرفه ناموفق بود.');}finally{this.busy.set(false);}
  }
  async checkout(){
    if(!this.sandboxEnabled()||!this.business()||this.busy())return;
    const value=this.amount().trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d.charCodeAt(0)>=1776?1776:1632)));
    if(!/^[0-9]{1,19}$/.test(value)||BigInt(value)<=0n||BigInt(value)>9223372036854775807n){this.error.set('مبلغ صحیح و مثبت به ریال وارد کنید.');return;}
    const requestId=this.checkoutRequest()??crypto.randomUUID();this.checkoutRequest.set(requestId);this.busy.set(true);this.error.set('');
    try{const result=await this.api.post<{intentId:string}>('/provider/businesses/'+encodeURIComponent(this.business())+'/payment-checkout',{purpose:'wallet',amountRial:value,requestId});
      await this.router.navigate(['/provider/payment-checkout',result.intentId]);
    }catch{this.error.set('ورود به درگاه ناموفق بود. برای تکرار همین درخواست دوباره تلاش کنید.');}finally{this.busy.set(false);}
  }
  async choose(id:string){if(this.busy()||this.checkoutRequest())return;this.business.set(id);this.page.set(1);await this.load();}
  async changePage(step:number){if(this.busy()||this.page()+step<1)return;this.page.update(p=>p+step);this.busy.set(true);this.error.set('');try{await this.refresh();}catch{this.error.set('دریافت تراکنش‌ها ناموفق بود.');}finally{this.busy.set(false);}}
  private async refresh(){
    const business=this.business();
    if(!business){this.wallet.set(null);this.payments.set([]);return;}
    const base='/'+this.role()+'/businesses/'+encodeURIComponent(business);
    const [wallet,payments]=await Promise.all([this.api.get<Wallet>(base+'/sms-wallet?page='+this.page()+'&size=50'),
      this.api.get<Payment[]>(base+'/payments?page=1&size=50')]);
    this.wallet.set(wallet);this.payments.set(payments);
  }
}
