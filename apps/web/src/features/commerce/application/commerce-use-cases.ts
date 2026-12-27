import { positiveRial,selectCommerceBusiness,paymentForBusiness,type Business,type CommerceRole,type Payment,type Plan,type SandboxCheckout,type Subscription,type Tariff,type Wallet } from '../domain/commerce';
export type CheckoutRequest={purpose:'wallet';amountRial:string;requestId:string}|{purpose:'subscription';planId:string;requestId:string};
export interface CommercePort {
 requireRole(role:CommerceRole):Promise<void>;
 businesses(role:CommerceRole):Promise<Business[]>;
 plans(role:CommerceRole):Promise<Plan[]>;
 paymentCapabilities():Promise<{sandboxEnabled:boolean}>;
 tariff(role:CommerceRole):Promise<{tariff:Tariff|null}>;
 saveTariff(amountRial:string):Promise<{tariff:Tariff}>;
 wallet(role:CommerceRole,id:string,page:number):Promise<Wallet>;
 payments(role:CommerceRole,id:string):Promise<Payment[]>;
 subscriptions(role:CommerceRole,id:string):Promise<Subscription[]>;
 savePlan(id:string|null,plan:Omit<Plan,'id'>):Promise<void>;
 grant(id:string,planId:string,requestId:string):Promise<void>;
 startCheckout(id:string,request:CheckoutRequest):Promise<{intentId:string}>;
 checkout(intentId:string):Promise<SandboxCheckout>;
 decide(intentId:string,decision:'paid'|'failed'):Promise<SandboxCheckout>;
}
export class CommerceUseCases{
 private readonly port:CommercePort;
 constructor(port:CommercePort){this.port=port;}
 async open(role:CommerceRole,requested:string|null,includePlans:boolean){
    await this.port.requireRole(role);
    const [plans,businesses]=await Promise.all([includePlans?this.port.plans(role):Promise.resolve([]),this.port.businesses(role)]);
    const sandboxEnabled=role==='provider'&&(await this.port.paymentCapabilities()).sandboxEnabled;
    return {plans,businesses,business:selectCommerceBusiness(businesses,requested),sandboxEnabled};
 }
 async wallet(role:CommerceRole,id:string,page:number){
    const [wallet,payments]=await Promise.all([this.port.wallet(role,id,page),this.port.payments(role,id)]);
    return {wallet,payments};
 }
 async returned(intentId:string,business:string,purpose:SandboxCheckout['purpose']){return paymentForBusiness(await this.port.checkout(intentId),business,purpose);}
 startCheckout(business:string,request:CheckoutRequest){
   if(!business||!request.requestId||request.purpose==='wallet'&&positiveRial(request.amountRial)===null||request.purpose==='subscription'&&!request.planId)throw new Error('Invalid checkout request');
   return this.port.startCheckout(business,request);
 }
}
