import type { RecurrenceUnit } from '../../recurrence/domain/service-recurrence';
import type { AdminCategory,AdminField,AdminId,BusinessData,FinancialReport,Row,Summary } from '../domain/admin-records';
export type AdminCommand=
 | {kind:'business';id:AdminId|null;input:{name:string;categoryId:AdminId;ownerMobile:string|null;province:string;city:string;address:string}}
 | {kind:'category';id:AdminId|null;input:{name:string;parentId?:AdminId|null;defaultIntervalDays?:number|null;updateDetails?:boolean}}
 | {kind:'field';id:AdminId|null;input:{label:string;categoryId:AdminId;type:string;required:boolean;options:string[]}}
 | {kind:'service';id:AdminId;input:{name:string;intervalDays:number;recurrenceUnit:RecurrenceUnit}}
 | {kind:'settings';days:number};
export interface AdminPort {
 status():Promise<{workspace?:boolean;localAcceptance?:boolean}>;
 me(production:boolean):Promise<{role:string;displayName?:string}>;
 logout():Promise<void>;
 summary(production:boolean):Promise<Summary>;
 report(days:number,page:number):Promise<FinancialReport>;
 businesses(production:boolean):Promise<BusinessData[]>;
 categories(production:boolean):Promise<AdminCategory[]>;
 fields(production:boolean):Promise<AdminField[]>;
 defaultReminder(production:boolean):Promise<number|null>;
 records(production:boolean,key:'users'|'businesses'|'services'|'visits'|'bookings'|'notifications'):Promise<Row[]>;
 execute(production:boolean,command:AdminCommand):Promise<void>;
}
export type AdminView=
 | {kind:'none'}
 | {kind:'dashboard';summary:Summary}
 | {kind:'report';financial:FinancialReport}
 | {kind:'businesses';rows:BusinessData[];categories:AdminCategory[]}
 | {kind:'catalog';categories:AdminCategory[];fields?:AdminField[]}
 | {kind:'settings';days:number|null}
 | {kind:'records';rows:Row[]};
export class AdminUseCases {
 private readonly port:AdminPort;
 constructor(port:AdminPort){this.port=port;}
 async read(production:boolean,localAcceptance:boolean,screen:string,days:number,page:number):Promise<AdminView>{
   switch(screen){
     case 'subscriptions':case 'wallets':case 'support':return {kind:'none'};
     case 'dashboard':return {kind:'dashboard',summary:await this.port.summary(production)};
     case 'financial-report':return production?{kind:'report',financial:await this.port.report(days,page)}:{kind:'none'};
     case 'businesses':
       if(production||localAcceptance){const [rows,categories]=await Promise.all([this.port.businesses(production),this.port.categories(production)]);return {kind:'businesses',rows,categories};}
       return {kind:'records',rows:await this.port.records(production,'businesses')};
     case 'categories':case 'fields':return {kind:'catalog',categories:await this.port.categories(production),fields:screen==='fields'?await this.port.fields(production):undefined};
     case 'settings':return {kind:'settings',days:await this.port.defaultReminder(production)};
     case 'users':case 'services':case 'visits':case 'bookings':case 'notifications':return {kind:'records',rows:await this.port.records(production,screen)};
     default:throw new Error('Unsupported admin screen');
   }
 }
}
