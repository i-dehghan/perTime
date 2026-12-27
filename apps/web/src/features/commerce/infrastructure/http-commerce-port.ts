import { Injectable,InjectionToken,inject } from '@angular/core';
import { OperationsApi } from '../../shared/infrastructure/operations-api';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import type { CommercePort,CheckoutRequest } from '../application/commerce-use-cases';
import type { Business,CommerceRole,Payment,Plan,SandboxCheckout,Subscription,Tariff,Wallet } from '../domain/commerce';
const key=encodeURIComponent;
@Injectable({providedIn:'root'})
class HttpCommercePort implements CommercePort{
 private readonly api=inject(OperationsApi);
 private readonly identity=inject(IDENTITY_SESSION);
 async requireRole(role:CommerceRole){if((await this.identity.me()).role!==role)throw new Error('Wrong role');}
 businesses(role:CommerceRole){return role==='admin'?this.api.get<Business[]>('/admin/subscription-businesses'):this.api.list<Business>('/provider/businesses');}
 plans(role:CommerceRole){return this.api.get<Plan[]>('/'+role+'/plans');}
 paymentCapabilities(){return this.api.get<{sandboxEnabled:boolean}>('/provider/payment-capabilities');}
 tariff(role:CommerceRole){return this.api.get<{tariff:Tariff|null}>('/'+role+'/sms-tariff');}
 saveTariff(amountRial:string){return this.api.post<{tariff:Tariff}>('/admin/sms-tariff',{amountRial});}
 private base(role:CommerceRole,id:string){return '/'+role+'/businesses/'+key(id);}
 wallet(role:CommerceRole,id:string,page:number){return this.api.get<Wallet>(this.base(role,id)+'/sms-wallet?page='+page+'&size=50');}
 payments(role:CommerceRole,id:string){return this.api.get<Payment[]>(this.base(role,id)+'/payments?page=1&size=50');}
 subscriptions(role:CommerceRole,id:string){return this.api.get<Subscription[]>(this.base(role,id)+'/subscriptions');}
 async savePlan(id:string|null,plan:Omit<Plan,'id'>){await this.api.post('/admin/plans'+(id?'/'+key(id):''),plan);}
 async grant(id:string,planId:string,requestId:string){await this.api.post(this.base('admin',id)+'/subscriptions',{planId,requestId});}
 startCheckout(id:string,request:CheckoutRequest){return this.api.post<{intentId:string}>(this.base('provider',id)+'/payment-checkout',request);}
 checkout(intentId:string){return this.api.get<SandboxCheckout>('/provider/payment-checkout/'+key(intentId));}
 decide(intentId:string,decision:'paid'|'failed'){return this.api.post<SandboxCheckout>('/provider/payment-checkout/'+key(intentId)+'/decision',{decision});}
}
export const COMMERCE_PORT=new InjectionToken<CommercePort>('Commerce capability',{providedIn:'root',factory:()=>inject(HttpCommercePort)});
