import type { DynamicField, FieldSnapshot } from '../../catalog/domain/preview-catalog-model';
import type { ServiceVisit } from '../../provider/domain/provider-client-model';
import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, timeout } from 'rxjs';
export interface NamedRow { id: number; name: string }
export interface ServiceRow extends NamedRow { categoryId: number; intervalDays: number; recurrenceUnit?: import('../../recurrence/domain/service-recurrence').RecurrenceUnit }
export interface FieldDefinition extends DynamicField { categoryId:number }
export type VisitRow = Omit<ServiceVisit,'categoryId'|'serviceId'|'customFields'> & {categoryId:number;serviceId:number;customFields?:FieldSnapshot[]};
export function toServiceVisit(v:VisitRow):ServiceVisit {return {...v,categoryId:String(v.categoryId),serviceId:String(v.serviceId),customFields:v.customFields??[]};}
@Injectable({providedIn:'root'})
export class WorkspaceApi {
 selectedBusinessId:number|null=null;
 private readonly http=inject(HttpClient);
 private readonly base='/api/v1/workspace';
 private readonly headers=new HttpHeaders({'X-PerTime-Workspace':'1'});
 status():Promise<{workspace?:boolean;ready?:boolean;localAcceptance?:boolean}>{return firstValueFrom(this.http.get<{workspace?:boolean;ready?:boolean;localAcceptance?:boolean}>('/api/v1/status').pipe(timeout(8000)));}
 get<T>(path:string):Promise<T>{return firstValueFrom(this.http.get<T>(this.base+path).pipe(timeout(8000)));}
 businessPhotoUrl(role:'provider'|'customer',id:string,version?:number):string {
   return this.base+'/'+role+'/businesses/'+encodeURIComponent(id)+'/photo'+(version===undefined?'':'?v='+version);
 }
 removeBusinessPhoto(id:string):Promise<void>{return firstValueFrom(this.http.delete<void>(this.base+'/provider/businesses/'+encodeURIComponent(id)+'/photo',{headers:this.headers}).pipe(timeout(8000)));}
 uploadBusinessPhoto(id:string,file:File):Promise<void>{return firstValueFrom(this.http.post<void>(this.base+'/provider/businesses/'+encodeURIComponent(id)+'/photo',file,{headers:this.headers.set('Content-Type',file.type)}).pipe(timeout(20000)));}
 post(path:string,body:object):Promise<unknown>{return firstValueFrom(this.http.post(this.base+path,body,{headers:this.headers}).pipe(timeout(8000)));}
}
