import type { TimeRange } from '../../shared/domain/persian-time-model';
import { pickBookingBusiness, type Booking, type BookingBusiness, type BookingId, type BookingOptions, type BookingRole, type BookingSlot, type CapacityWatch } from '../domain/booking';

export type BookingCommand =
  | {kind:'create';businessId:BookingId;slot:BookingSlot}
  | {kind:'reschedule';businessId:BookingId;bookingId:BookingId;slot:Omit<BookingSlot,'serviceId'>}
  | {kind:'cancel';businessId:BookingId;bookingId:BookingId}
  | {kind:'status';businessId:BookingId;bookingId:BookingId;status:string}
  | {kind:'watch';businessId:BookingId;slot:BookingSlot}
  | {kind:'stop-watch';businessId:BookingId;watchId:string}
  | {kind:'capacity';businessId:BookingId;capacity:number};

export interface BookingPort {
  isLocal():Promise<boolean>;
  localProviderSelection():number|null;
  listBusinesses(local:boolean,role:BookingRole):Promise<BookingBusiness[]>;
  readBookings(local:boolean,role:BookingRole,businesses:BookingBusiness[],id:BookingId|null):Promise<Booking[]>;
  readOptions(local:boolean,id:BookingId):Promise<BookingOptions>;
  readWatches(id:BookingId):Promise<CapacityWatch[]>;
  availability(local:boolean,id:BookingId,date:string,serviceId:string,exclude:BookingId|null):Promise<TimeRange[]>;
  execute(local:boolean,command:BookingCommand):Promise<void>;
}
export class BookingUseCases {
  private readonly port:BookingPort;
  constructor(port:BookingPort){this.port=port;}
  async open(role:BookingRole,existing:BookingId|null,initial:string|null){
    const local=await this.port.isLocal();
    const businesses=await this.port.listBusinesses(local,role);
    const preferred=existing??(local?Number(initial)||null:initial)??(local&&role==='provider'?this.port.localProviderSelection():null);
    return {local,businesses,businessId:pickBookingBusiness(businesses,preferred)};
  }
  async refresh(local:boolean,role:BookingRole,businesses:BookingBusiness[],id:BookingId|null){
    const bookings=await this.port.readBookings(local,role,businesses,id);
    if(role==='provider')return {bookings,options:null,capacity:businesses.find(b=>b.id===id)?.bookingCapacity??1};
    return {bookings,options:id===null?null:await this.port.readOptions(local,id),capacity:1};
  }
  getAvailability(local:boolean,id:BookingId,date:string,serviceId:string,exclude:BookingId|null){
    return this.port.availability(local,id,date,serviceId,exclude);
  }
  getWatches(id:BookingId){return this.port.readWatches(id);}
  commit(local:boolean,command:BookingCommand){return this.port.execute(local,command);}
}
