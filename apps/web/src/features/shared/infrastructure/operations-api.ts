import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, timeout } from 'rxjs';

export interface OperationBusiness {
  id: string; name: string; categoryId: string | null; categoryName?: string | null; isSaved?: boolean; hasPhoto?: boolean; mainCategoryId?:string|null; mainCategoryName?:string|null; isMuted?:boolean; province: string; city: string; address: string; bookingCapacity: number; latitude?: number | null; longitude?: number | null;
}
export interface CustomerRecurring {
  businessId: string; visitId: string; serviceId: string; serviceName: string; visitedOn: string;
  baseDue: string; providerDue: string; suggestedDue: string; effectiveDue: string;
  remindersEnabled: boolean; leadDays: number | null; weekdays: number; customerOverride: string | null;
  recurrenceUnit?: import('../../recurrence/domain/service-recurrence').RecurrenceUnit|null; recurrenceCount?:number|null;
  visitedAtUtc?:string|null; baseDueAtUtc?:string|null; providerDueAtUtc?:string|null; suggestedDueAtUtc?:string|null; effectiveDueAtUtc?:string|null;
}
export interface OperationVisit {
  id: string; serviceName: string; visitedOn: string; baseDue: string; providerDue: string; visitedAtUtc?:string|null; baseDueAtUtc?:string|null; providerDueAtUtc?:string|null; customFields?:{id:string;label:string;value:string}[];
}
export interface OperationBooking {
  id: string; businessServiceId: string; serviceName: string; customerName?: string; date: string; start: string; end: string; status: string;
}
export type { SandboxCheckout } from '../../commerce/domain/commerce';
@Injectable({providedIn: 'root'})
export class OperationsApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/operations';
  selectedBusinessId:string|null=null;
  private readonly headers = new HttpHeaders({'X-PerTime-Identity':'1'});
  get<T>(path:string):Promise<T>{return firstValueFrom(this.http.get<T>(this.base+path).pipe(timeout(8000)));}
  post<T=void>(path:string,body:object):Promise<T>{return firstValueFrom(this.http.post<T>(this.base+path,body,{headers:this.headers}).pipe(timeout(8000)));}
  removeBusinessPhoto(id:string):Promise<void>{return firstValueFrom(this.http.delete<void>(this.base+'/provider/businesses/'+encodeURIComponent(id)+'/photo',{headers:this.headers}).pipe(timeout(8000)));}
  uploadBusinessPhoto(id:string,file:File):Promise<void>{return firstValueFrom(this.http.post<void>(this.base+'/provider/businesses/'+encodeURIComponent(id)+'/photo',file,
    {headers:this.headers.set('Content-Type',file.type)}).pipe(timeout(20000)));}
  businessPhotoUrl(role:'provider'|'customer',id:string,version?:number):string{
    return this.base+'/'+role+'/businesses/'+encodeURIComponent(id)+'/photo'+(version===undefined?'':'?v='+version);
  }
  async list<T>(path: string): Promise<T[]> {
    const all: T[] = [];
    // A bounded page loop prevents accidental unbounded client allocations; do not silently truncate.
    for (let page = 1; page <= 100; page++) {
      const rows = await firstValueFrom(this.http.get<T[]>(this.base + path, {params: {page, size: 100}}).pipe(timeout(8000)));
      all.push(...rows);
      if (rows.length < 100) return all;
    }
    throw new Error('Result exceeds the portal page limit.');
  }
}
