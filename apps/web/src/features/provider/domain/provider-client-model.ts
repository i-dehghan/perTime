import type { FieldSnapshot } from '../../catalog/domain/preview-catalog-model';
export interface Client { id:number; name:string; mobile:string; confirmed:boolean; }
export interface ServiceVisit { id:number; clientId:number; service:string; date:string; nextDate:string; categoryId:string; serviceId:string; customFields:FieldSnapshot[]; note:string; recurrenceUnit?:import('../../recurrence/domain/service-recurrence').RecurrenceUnit|null; recurrenceCount?:number|null; visitedAtUtc?:string|null; baseDueAtUtc?:string|null; providerDueAtUtc?:string|null; }
export function canonicalMobile(input:string):string|null {
  const value=input.replace(/[۰-۹٠-٩]/g,d=>String(d.charCodeAt(0)-(d>='۰'?0x6f0:0x660))).replace(/[ -]/g,'');
  return /^(?:0|\+98|0098)9(?![46])[0-9]{9}$/.test(value)?'0'+value.slice(-10):null;
}
function validDate(value:string):boolean {
  if(!/^\d{4}-\d{2}-\d{2}$/.test(value))return false;
  const d=new Date(value+'T12:00:00Z');
  return !Number.isNaN(d.getTime())&&d.toISOString().slice(0,10)===value;
}
export function validVisitDates(date:string,next:string,today:string):boolean {
  return validDate(date)&&date<=today&&(!next||(validDate(next)&&next>date));
}
