import { Injectable,InjectionToken,inject } from '@angular/core';
import { OperationsApi } from '../../shared/infrastructure/operations-api';
import { WorkspaceApi,type NamedRow,type FieldDefinition } from '../../shared/infrastructure/workspace-api';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import type { AdminPort,AdminCommand } from '../application/admin-use-cases';
import type { AdminCategory,AdminField,BusinessData,FinancialReport,Row,Summary } from '../domain/admin-records';
@Injectable({providedIn:'root'})
class HttpAdminPort implements AdminPort {
 private readonly workspace=inject(WorkspaceApi);
 private readonly operations=inject(OperationsApi);
 private readonly identity=inject(IDENTITY_SESSION);
 private transport(production:boolean){return production?this.operations:this.workspace;}
 status(){return this.workspace.status();}
 me(production:boolean){return production?this.identity.me():this.workspace.get<{role:string;displayName?:string}>('/me');}
 logout(){return this.identity.logout();}
 summary(production:boolean){return this.transport(production).get<Summary>('/admin/summary');}
 report(days:number,page:number){return this.operations.get<FinancialReport>('/admin/financial-report?days='+days+'&page='+page+'&size=25');}
 businesses(production:boolean){return production?this.operations.list<BusinessData>('/admin/businesses'):this.workspace.get<BusinessData[]>('/admin/businesses');}
 categories(production:boolean){return production?this.operations.get<AdminCategory[]>('/admin/categories'):this.workspace.get<NamedRow[]>('/categories');}
 fields(production:boolean){return production?this.operations.get<AdminField[]>('/admin/fields'):this.workspace.get<FieldDefinition[]>('/fields');}
 async defaultReminder(production:boolean){return (await this.transport(production).get<{days:number|null}>('/admin/reminder-default')).days;}
 records(production:boolean,key:'users'|'businesses'|'services'|'visits'|'bookings'|'notifications'){return production?this.operations.list<Row>('/admin/records/'+key):this.workspace.get<Row[]>('/admin/records/'+key);}
 async execute(production:boolean,command:AdminCommand){
   const api=this.transport(production);
   if(command.kind==='settings'){await api.post('/admin/reminder-default',{days:command.days});return;}
   const name=command.kind==='business'?'businesses':command.kind==='category'?'categories':command.kind==='field'?'fields':'services';
   const prefix=production||command.kind==='business'||command.id!==null?'/admin':'';
   const path=prefix+'/'+name+(command.id===null?'':'/'+encodeURIComponent(String(command.id)));
   await api.post(path,command.input);
 }
}
export const ADMIN_PORT=new InjectionToken<AdminPort>('Admin capability',{providedIn:'root',factory:()=>inject(HttpAdminPort)});
