import type { RecurrenceUnit } from '../../recurrence/domain/service-recurrence';
import type { DynamicField } from '../../catalog/domain/preview-catalog-model';
import type { Client,ServiceVisit } from './provider-client-model';
export type ProviderId=number|string;
export interface Named {id:ProviderId;name:string}
export type ProviderClient=Omit<Client,'id'>&{id:ProviderId};
export type ProviderField=Omit<DynamicField,'id'>&{id:ProviderId};
export type ProviderSnapshot=ProviderField&{value:string};
export type ProviderVisit=Omit<ServiceVisit,'id'|'clientId'|'customFields'>&{id:ProviderId;clientId:ProviderId;customFields:ProviderSnapshot[]};
export type DashboardVisit=Omit<ServiceVisit,'id'|'clientId'|'customFields'>&{id:ProviderId;clientId:ProviderId;customFields:{id:ProviderId;label:string;value:string}[]};
export type CatalogService=Named&{categoryId:ProviderId;intervalDays:number;recurrenceUnit?:RecurrenceUnit;isActive?:boolean;durationMinutes?:number|null};
export type CatalogField=ProviderField&{categoryId:ProviderId;serviceId?:ProviderId};
export type ServiceField={id:ProviderId;serviceId:ProviderId;label:string;type:'text'|'number'|'select';required:false;options:string[];isActive:boolean;isShadowed?:boolean};
export type ProviderCategory=Named&{parentId?:ProviderId|null;defaultIntervalDays?:number|null};
export interface BusinessProfile {firstName:string;lastName:string;province:string;city:string;address:string;latitude:number|null;longitude:number|null;categoryId:ProviderId|null;hasPhoto?:boolean}
export interface BusinessProfileWrite {id:ProviderId|null;firstName:string;lastName:string;name:string;province:string;city:string;address:string;latitude:number|null;longitude:number|null;requestId?:string|null}
export interface WorkDay {enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}
export interface WorkSchedule {days:WorkDay[];holidays:string[];slotMinutes:number}
export interface ServiceWrite {name:string;intervalDays:number;durationMinutes:number;recurrenceUnit:RecurrenceUnit;categoryId?:ProviderId}
export interface ServiceFieldWrite {label:string;type:ServiceField['type'];options:string[]}
export interface VisitWrite {id:ProviderId|null;clientId:ProviderId;serviceId:ProviderId;date:string;visitTime:string|null;nextDate:string|null;note:string;fields:{id:ProviderId;value:string}[];requestId?:string|null}
export interface ClientWorkspace {clients:ProviderClient[];visits:ProviderVisit[];categories:Named[];services:CatalogService[];fields:CatalogField[]}
export interface ProviderDashboard {clients:ProviderClient[];visits:DashboardVisit[];due:DashboardVisit[];pendingBookings:number}
export function selectProviderBusiness(businesses:Named[],requested:ProviderId|null):ProviderId|null{
  return businesses.some(b=>b.id===requested)?requested:businesses.length===1?businesses[0].id:null;
}
export function scopedCategories(categories:Named[],services:CatalogService[],visits:{categoryId:ProviderId}[]):Named[]{
  return categories.filter(c=>services.some(s=>s.categoryId===c.id)||visits.some(v=>v.categoryId===c.id));
}
