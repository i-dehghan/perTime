import { Injectable,InjectionToken,inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom,timeout } from 'rxjs';
import type { ReachabilityPort,PublicStatus } from '../application/reachability';
@Injectable({providedIn:'root'})
class HttpReachability implements ReachabilityPort {
 private readonly http=inject(HttpClient);
 status(){return firstValueFrom(this.http.get<PublicStatus>('/api/v1/status').pipe(timeout(8000)));}
 async probe(){await firstValueFrom(this.http.get('/api/v1/status').pipe(timeout(4000)));}
}
export const REACHABILITY_PORT=new InjectionToken<ReachabilityPort>('Public connectivity status',{providedIn:'root',factory:()=>inject(HttpReachability)});
