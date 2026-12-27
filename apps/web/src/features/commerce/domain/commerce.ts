export type CommerceRole='provider'|'admin';
export interface Plan {id:string;name:string;durationDays:number;priceRial:number;isActive:boolean}
export interface Subscription {id:string;planId:string;planName:string;durationDays:number;priceRial:number;startsUtc:string;endsUtc:string;state:string;source:string}
export interface Business {id:string;name:string}
export interface WalletMovement {id:string;sequence:number;kind:string;amountRial:string;balanceAfterRial:string;createdUtc:string}
export interface SmsDelivery {id:string;localId:string;state:string;chargeRial:string;providerMessageId:string|null;createdUtc:string;lastStatusCheckUtc?:string|null;lastStatusCode?:number|null}
export interface Wallet {balanceRial:string;availableRial:string;reservedRial:string;entries:WalletMovement[];deliveries:SmsDelivery[]}
export interface Payment {id:string;purpose:string;gateway:string;amountRial:string;state:string;createdUtc:string;settledUtc:string|null}
export interface Tariff {amountRial:string;createdUtc:string}
export interface SandboxCheckout {
  intentId:string;businessId:string;businessName:string;purpose:'wallet'|'subscription';amountRial:string;
  planName:string|null;state:'created'|'bound'|'settled'|'failed';gatewayState:'pending'|'paid'|'failed';reference:string|null;
}
export function positiveRial(raw:string):string|null{
  const value=raw.trim().replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d.charCodeAt(0)>=1776?1776:1632)));
  return /^[0-9]{1,19}$/.test(value)&&BigInt(value)>0n&&BigInt(value)<=9223372036854775807n?value:null;
}
export function paymentForBusiness(item:SandboxCheckout,business:string,purpose:SandboxCheckout['purpose']):SandboxCheckout|null{
  return item.businessId===business&&item.purpose===purpose?item:null;
}
export function selectCommerceBusiness(businesses:Business[],requested:string|null):string{
 return requested!==null&&businesses.some(b=>b.id===requested)?requested:businesses.length===1?businesses[0].id:'';
}
