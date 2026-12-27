import { parseDay } from '../../shared/domain/jalali-date';
import { bookingCandidates, overlapsOwnBooking, timeMinutes, type TimeRange } from '../../shared/domain/persian-time-model';

export type BookingId=number|string;
export type BookingRole='customer'|'provider';
export interface Booking {id:BookingId;businessId:BookingId;businessName:string;serviceId:BookingId;service:string;date:string;start:string;end:string;status:string;customerName:string}
export interface CapacityWatch {id:string;businessServiceId:string;serviceName:string;date:string;start:string;end:string;isActive:boolean;fulfilledUtc:string|null}
export interface WorkDay {enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}
export interface BookingBusiness {id:BookingId;name:string;bookingCapacity?:number}
export interface BookingOptions {isMuted?:boolean;services:{id:BookingId;name:string;durationMinutes?:number|null}[];schedule:{days:WorkDay[];holidays:string[];slotMinutes:number}}
export interface BookingSlot extends TimeRange {date:string;serviceId:BookingId}

export function serviceDuration(options:BookingOptions|null,serviceId:string):number {
  return options?.services.find(s=>String(s.id)===serviceId)?.durationMinutes??options?.schedule.slotMinutes??60;
}
export function scheduledSlots(date:string,serviceId:string,options:BookingOptions|null,now:{date:string;minute:number},futureOnly=true):TimeRange[]{
  const day=parseDay(date);
  if(!day||!options||!serviceId||date<now.date||options.schedule.holidays.includes(date))return [];
  const d=options.schedule.days[(day.getDay()+1)%7];if(!d?.enabled)return [];
  const slots=bookingCandidates([{start:d.start,end:d.end},...(d.second?[{start:d.start2,end:d.end2}]:[])],options.schedule.slotMinutes??60,serviceDuration(options,serviceId));
  return futureOnly?slots.filter(slot=>timeMinutes(slot.start)>=(date===now.date?now.minute+1:0)):slots;
}
export function selectableSlot(date:string,slot:TimeRange,now:{date:string;minute:number},busy:boolean,watchMode:boolean,ready:boolean,available:readonly TimeRange[],bookings:Booking[],editing:BookingId|null):boolean {
  return !busy&&(date>now.date||date===now.date&&timeMinutes(slot.start)>now.minute)&&(watchMode||ready&&!overlapsOwnBooking(date,slot,bookings,editing)&&available.some(r=>r.start===slot.start&&r.end===slot.end));
}
export function pickBookingBusiness(businesses:readonly BookingBusiness[],preferred:BookingId|null):BookingId|null {
  return businesses.some(b=>b.id===preferred)?preferred:businesses.length===1?businesses[0].id:null;
}
