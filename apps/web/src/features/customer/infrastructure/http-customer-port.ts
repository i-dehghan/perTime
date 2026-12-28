import { Injectable,InjectionToken,inject } from '@angular/core';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import { OperationsApi,type CustomerRecurring,type OperationBusiness,type OperationVisit } from '../../shared/infrastructure/operations-api';
import { WorkspaceApi } from '../../shared/infrastructure/workspace-api';
import type { CustomerPort } from '../application/customer-use-cases';
import type { Business,CustomerBusinessDetails,CustomerData,History,Preferences,RowId,BusinessSchedule } from '../domain/connected-customer';
import type { ExploreCursor,ExplorePage,ExploreBusiness } from '../domain/explore-model';
import { explorePath } from './explore-path';
const key=(id:RowId)=>encodeURIComponent(String(id));
@Injectable({providedIn:'root'})
class HttpCustomerPort implements CustomerPort{
 private readonly workspace=inject(WorkspaceApi);
 private readonly operations=inject(OperationsApi);
 private readonly identity=inject(IDENTITY_SESSION);
 status(){return this.workspace.status();}
 async connectedData(local:boolean):Promise<CustomerData>{
   if(local)return this.workspace.get<CustomerData>('/customer/businesses');
   if((await this.identity.me()).role!=='customer')throw new Error('Wrong role');
   const businesses=await this.operations.list<OperationBusiness>('/customer/businesses');
   const obligations=await this.operations.list<CustomerRecurring>('/customer/recurring');
   const rows:Business[]=businesses.map(b=>({id:b.id,name:b.name,categoryId:b.categoryId??'',categoryName:b.categoryName??'',isSaved:b.isSaved===true,hasPhoto:b.hasPhoto===true,mainCategoryId:b.mainCategoryId,mainCategoryName:b.mainCategoryName,city:b.city,address:b.address,latitude:b.latitude,longitude:b.longitude,enabled:!b.isMuted,weekdays:obligations.find(r=>r.businessId===b.id)?.weekdays??0}));
   const visits:History[]=obligations.map(r=>({id:r.visitId,businessId:r.businessId,serviceId:r.serviceId,service:r.serviceName,date:r.visitedOn,baseDue:r.baseDue,nextDate:r.providerDue,suggestedDue:r.suggestedDue,effectiveDue:r.effectiveDue,customerOverride:r.customerOverride,customFields:[],remindersEnabled:r.remindersEnabled,recurringActive:true,visitedAtUtc:r.visitedAtUtc,baseDueAtUtc:r.baseDueAtUtc,providerDueAtUtc:r.providerDueAtUtc,suggestedDueAtUtc:r.suggestedDueAtUtc,effectiveDueAtUtc:r.effectiveDueAtUtc}));
   return {businesses:rows,visits};
 }
 async details(local:boolean,id:string):Promise<CustomerBusinessDetails&{history?:History[]}>{
   const base='/customer/businesses/'+key(id);
   if(local){
     const {schedule,services}=await this.workspace.get<{services:{id:RowId;name:string}[];schedule:{days:{enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}[];holidays:string[]}}>(base+'/booking-options');
     return {services,preferences:null,schedule:{holidays:schedule.holidays,workIntervals:schedule.days.flatMap((d,weekday)=>d.enabled?[{weekday,ordinal:0,start:d.start,end:d.end},...(d.second?[{weekday,ordinal:1,start:d.start2,end:d.end2}]:[])]:[])}};
   }
   const [history,preferences,schedule]=await Promise.all([
     this.operations.list<OperationVisit>(base+'/visit-history'),
     this.operations.get<Preferences>(base+'/preferences'),
     this.operations.get<BusinessSchedule&{services:{id:RowId;name:string}[]}>(base+'/booking-options')
   ]);
   return {preferences,schedule,services:schedule.services,history:history.map(v=>({id:v.id,businessId:id,serviceId:'',service:v.serviceName,date:v.visitedOn,baseDue:v.baseDue,nextDate:v.providerDue,suggestedDue:v.providerDue,effectiveDue:v.providerDue,customerOverride:null,customFields:v.customFields??[],visitedAtUtc:v.visitedAtUtc,baseDueAtUtc:v.baseDueAtUtc,providerDueAtUtc:v.providerDueAtUtc,suggestedDueAtUtc:v.providerDueAtUtc,effectiveDueAtUtc:v.providerDueAtUtc}))};
 }
 explore(local:boolean,query:string,category:string,savedOnly:boolean,cursor:ExploreCursor|null){return (local?this.workspace:this.operations).get<ExplorePage>(explorePath(query,category,savedOnly,cursor));}
 publicProfile(local:boolean,id:string){return (local?this.workspace:this.operations).get<ExploreBusiness>('/customer/explore/'+key(id));}
 recurring(){return this.operations.list<CustomerRecurring>('/customer/recurring');}
 async setReminder(local:boolean,id:RowId,enabled:boolean){await (local?this.workspace:this.operations).post('/customer/businesses/'+key(id)+(local?'/enabled':'/reminder-enabled'),{enabled});}
 async setSaved(id:RowId,saved:boolean){await this.operations.post('/customer/businesses/'+key(id)+'/saved',{saved});}
 async setWeekdays(id:RowId,weekdays:number){await this.workspace.post('/customer/businesses/'+key(id)+'/weekdays',{weekdays});}
 async setDue(local:boolean,visit:History,overrideDate:string|null,reset:boolean){if(local)await this.workspace.post('/customer/visits/'+key(visit.id)+'/due-date',{overrideDate});else await this.operations.post('/customer/businesses/'+key(visit.businessId)+'/visits/'+key(visit.id)+'/due-date',{overrideDate,reset});}
 async setPreferences(id:RowId,preferences:Preferences){await this.operations.post('/customer/businesses/'+key(id)+'/preferences',preferences);}
 photoUrl(local:boolean,id:RowId){return (local?this.workspace:this.operations).businessPhotoUrl('customer',String(id));}
}
export const CUSTOMER_PORT=new InjectionToken<CustomerPort>('Customer capability',{providedIn:'root',factory:()=>inject(HttpCustomerPort)});
