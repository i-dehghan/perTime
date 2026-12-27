import { Injectable,InjectionToken,inject } from '@angular/core';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import { OperationsApi } from '../../shared/infrastructure/operations-api';
import type { SupportPort } from '../application/support-port';
import type { Role,Detail,Ticket } from '../domain/support-records';
@Injectable({providedIn:'root'})
class HttpSupportPort implements SupportPort{
 private readonly api=inject(OperationsApi);
 private readonly identity=inject(IDENTITY_SESSION);
 async requireRole(role:Role){if((await this.identity.me()).role!==role)throw new Error('Role mismatch');}
 private base(role:Role){return '/'+role+'/support';}
 tickets(role:Role,page:number){return this.api.get<Ticket[]>(this.base(role)+'?page='+page+'&size=50');}
 detail(role:Role,id:string,page:number){return this.api.get<Detail>(this.base(role)+'/'+encodeURIComponent(id)+'?page='+page+'&size=100');}
 create(role:Role,requestId:string,subject:string,body:string){return this.api.post<{id:string}>(this.base(role),{requestId,subject,body});}
 async reply(role:Role,id:string,requestId:string,body:string){await this.api.post(this.base(role)+'/'+encodeURIComponent(id)+'/messages',{requestId,body});}
 async status(role:Role,id:string,state:string){await this.api.post(this.base(role)+'/'+encodeURIComponent(id)+'/status',{state});}
}
export const SUPPORT_PORT=new InjectionToken<SupportPort>('Support capability',{providedIn:'root',factory:()=>inject(HttpSupportPort)});
