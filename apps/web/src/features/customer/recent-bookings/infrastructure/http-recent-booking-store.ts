import { Injectable,inject } from '@angular/core';
import { OperationsApi } from '../../../shared/infrastructure/operations-api';
import { WorkspaceApi } from '../../../shared/infrastructure/workspace-api';
import type { RecentBookingReadPort } from '../application/recent-booking-query';
import type { RecentBookingPage } from '../domain/recent-booking';
@Injectable({providedIn:'root'})
export class HttpRecentBookingStore implements RecentBookingReadPort {
  private readonly workspace=inject(WorkspaceApi);
  private readonly operations=inject(OperationsApi);
  read(local:boolean,page:number):Promise<RecentBookingPage>{
    return (local?this.workspace:this.operations).get<RecentBookingPage>('/customer/bookings/recent?page='+page);
  }
}
