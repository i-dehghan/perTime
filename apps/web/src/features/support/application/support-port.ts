import type { Role,Ticket,Detail } from '../domain/support-records';
export interface SupportPort{
  requireRole(role:Role):Promise<void>;
  tickets(role:Role,page:number):Promise<Ticket[]>;
  detail(role:Role,id:string,page:number):Promise<Detail>;
  create(role:Role,requestId:string,subject:string,body:string):Promise<{id:string}>;
  reply(role:Role,id:string,requestId:string,body:string):Promise<void>;
  status(role:Role,id:string,state:string):Promise<void>;
}
