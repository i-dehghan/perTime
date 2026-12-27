import { Injectable,InjectionToken,inject } from '@angular/core';
import { OperationsApi,type OperationBusiness,type OperationBooking } from '../../shared/infrastructure/operations-api';
import { WorkspaceApi,type NamedRow } from '../../shared/infrastructure/workspace-api';
import type { TimeRange } from '../../shared/domain/persian-time-model';
import type { BookingCommand,BookingPort } from '../application/booking-use-cases';
import type { Booking,BookingBusiness,BookingId,BookingOptions,BookingRole,CapacityWatch } from '../domain/booking';

const key=(id:BookingId)=>encodeURIComponent(String(id));
@Injectable({providedIn:'root'})
class HttpBookingPort implements BookingPort {
  private readonly workspace=inject(WorkspaceApi);
  private readonly operations=inject(OperationsApi);
  async isLocal(){return (await this.workspace.status()).workspace===true;}
  localProviderSelection(){return this.workspace.selectedBusinessId;}
  async listBusinesses(local:boolean,role:BookingRole):Promise<BookingBusiness[]>{
    return local?(role==='customer'?(await this.workspace.get<{businesses:NamedRow[]}>('/customer/businesses')).businesses:await this.workspace.get<NamedRow[]>('/businesses')):this.operations.list<OperationBusiness>('/'+role+'/businesses');
  }
  async readBookings(local:boolean,role:BookingRole,businesses:BookingBusiness[],id:BookingId|null):Promise<Booking[]>{
    if(local)return role==='provider'?(id===null?[]:this.workspace.get<Booking[]>(`/businesses/${id}/bookings`)):this.workspace.get<Booking[]>('/customer/bookings');
    const selected=businesses.filter(b=>role==='customer'?(id===null||b.id===id):b.id===id);
    return (await Promise.all(selected.map(async b=>(await this.operations.list<OperationBooking>('/'+role+'/businesses/'+key(b.id)+'/bookings')).map(v=>({id:v.id,businessId:b.id,businessName:b.name,serviceId:v.businessServiceId,service:v.serviceName,date:v.date,start:v.start.slice(0,5),end:v.end.slice(0,5),status:v.status,customerName:v.customerName??''}))))).flat();
  }
  async readOptions(local:boolean,id:BookingId):Promise<BookingOptions>{
    const path='/customer/businesses/'+key(id)+'/booking-options';
    if(local)return this.workspace.get<BookingOptions>(path);
    const opt=await this.operations.get<{services:{id:string;name:string;durationMinutes?:number|null}[];workIntervals:{weekday:number;ordinal:number;start:string;end:string}[];holidays:string[];isMuted:boolean;slotMinutes:number}>(path);
    const days=Array.from({length:7},(_,i)=>{const a=opt.workIntervals.filter(w=>w.weekday===i).sort((a,b)=>a.ordinal-b.ordinal);return {enabled:a.length>0,start:a[0]?.start.slice(0,5)??'',end:a[0]?.end.slice(0,5)??'',second:a.length>1,start2:a[1]?.start.slice(0,5)??'',end2:a[1]?.end.slice(0,5)??''};});
    return {isMuted:opt.isMuted,services:opt.services,schedule:{days,holidays:opt.holidays,slotMinutes:opt.slotMinutes}};
  }
  readWatches(id:BookingId){return this.operations.get<CapacityWatch[]>('/customer/businesses/'+key(id)+'/capacity-watches');}
  availability(local:boolean,id:BookingId,date:string,serviceId:string,exclude:BookingId|null):Promise<TimeRange[]>{
    const query=new URLSearchParams({date,slots:'true',serviceId});if(exclude!==null)query.set('exclude',String(exclude));
    return (local?this.workspace:this.operations).get<TimeRange[]>('/customer/businesses/'+key(id)+'/booking-availability?'+query.toString());
  }
  async execute(local:boolean,command:BookingCommand):Promise<void>{
    const api=local?this.workspace:this.operations;
    const customer=local?'/customer/bookings':'/customer/businesses/'+key(command.businessId)+'/bookings';
    const provider=(local?'/businesses/':'/provider/businesses/')+key(command.businessId);
    switch(command.kind){
      case 'create':await api.post(customer,{businessId:command.businessId,...command.slot});break;
      case 'reschedule':await api.post(customer+'/'+key(command.bookingId)+'/reschedule',command.slot);break;
      case 'cancel':await api.post(customer+'/'+key(command.bookingId)+'/cancel',{});break;
      case 'status':await api.post(provider+'/bookings/'+key(command.bookingId)+'/status',{status:command.status});break;
      case 'watch':if(local)throw new Error('Capacity watch is not available locally');await api.post('/customer/businesses/'+key(command.businessId)+'/capacity-watches',command.slot);break;
      case 'stop-watch':if(local)throw new Error('Capacity watch is not available locally');await api.post('/customer/businesses/'+key(command.businessId)+'/capacity-watches/'+key(command.watchId)+'/stop',{});break;
      case 'capacity':if(local)throw new Error('Capacity settings are not available locally');await api.post(provider+'/booking-capacity',{capacity:command.capacity});break;
    }
  }
}
export const BOOKING_PORT=new InjectionToken<BookingPort>('Booking capability',{providedIn:'root',factory:()=>inject(HttpBookingPort)});
