import type { RecentBookingPage } from '../domain/recent-booking';
export interface RecentBookingReadPort { read(local:boolean,page:number):Promise<RecentBookingPage> }
export class RecentBookingQuery {
  private readonly store:RecentBookingReadPort;
  constructor(store:RecentBookingReadPort){this.store=store;}
  execute(local:boolean,page=1):Promise<RecentBookingPage>{
    if(!Number.isInteger(page)||page<1||page>10000)throw new RangeError('Invalid recent booking page');
    return this.store.read(local,page);
  }
}
