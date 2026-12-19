import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, timeout } from 'rxjs';
export interface NamedRow { id: number; name: string }
export interface ServiceRow extends NamedRow { categoryId: number; intervalDays: number }
@Injectable({providedIn:'root'})
export class DemoCatalogApi {
 private readonly http=inject(HttpClient);
 private readonly base='/api/v1/demo';
 private readonly headers=new HttpHeaders({'X-PerTime-Demo':'1'});
 status():Promise<{demo?:boolean}>{return firstValueFrom(this.http.get<{demo?:boolean}>('/api/v1/status').pipe(timeout(8000)));}
 get<T>(path:string):Promise<T>{return firstValueFrom(this.http.get<T>(this.base+path).pipe(timeout(8000)));}
 post(path:string,body:object):Promise<unknown>{return firstValueFrom(this.http.post(this.base+path,body,{headers:this.headers}).pipe(timeout(8000)));}
}
