import { Injectable,InjectionToken,inject } from '@angular/core';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import { OperationsApi,type OperationBusiness } from '../../shared/infrastructure/operations-api';
import { WorkspaceApi,type NamedRow } from '../../shared/infrastructure/workspace-api';
import type { RelationshipPort } from '../application/relationship-use-cases';
import type { RelationshipRole,RelationshipDecision,InviteGrant,CustomerRequest,ProviderRequest,Receipt } from '../domain/relationships';
const key=encodeURIComponent;
@Injectable({providedIn:'root'})
class HttpRelationshipPort implements RelationshipPort {
 private readonly workspace=inject(WorkspaceApi);
 private readonly operations=inject(OperationsApi);
 private readonly identity=inject(IDENTITY_SESSION);
 private transport(local:boolean){return local?this.workspace:this.operations;}
 async localAcceptance(){return (await this.workspace.status()).localAcceptance===true;}
 async requireRole(role:RelationshipRole){if((await this.identity.me(role)).role!==role)throw new Error('Role mismatch');}
 async businesses(local:boolean,role:RelationshipRole){
   return local?(role==='customer'?(await this.workspace.get<{businesses:NamedRow[]}>('/customer/businesses')).businesses:await this.workspace.get<NamedRow[]>('/businesses')).map(b=>({id:String(b.id),name:b.name})):this.operations.list<OperationBusiness>('/'+role+'/businesses');
 }
 customerRequests(local:boolean){return this.transport(local).get<CustomerRequest[]>('/customer/relationships');}
 private providerPath(local:boolean,id:string){return (local?'/businesses/':'/provider/businesses/')+key(id)+'/relationships';}
 providerRequests(local:boolean,id:string){return this.transport(local).get<ProviderRequest[]>(this.providerPath(local,id));}
 async requestRelationship(local:boolean,id:string,mobile:string){await this.transport(local).post(this.providerPath(local,id),{mobile});}
 async requestByCustomer(local:boolean,id:string){await this.transport(local).post('/customer/relationships/request',{businessId:local?Number(id):id});}
 async issueInvitation(local:boolean,id:string){return await this.transport(local).post(this.providerPath(local,id)+'/qr/issue',{}) as InviteGrant;}
 async redeemInvitation(local:boolean,code:string){await this.transport(local).post('/customer/relationships/qr/redeem',{code});}
 async providerDecide(local:boolean,business:string,id:string,state:RelationshipDecision){await this.transport(local).post(this.providerPath(local,business)+'/'+key(id)+'/decision',{state});}
 async decide(local:boolean,id:string,state:RelationshipDecision){await this.transport(local).post('/customer/relationships/'+key(id)+'/decision',{state});}
 private async post<T>(local:boolean,path:string,body:object):Promise<T>{return local?this.workspace.post(path,body) as Promise<T>:this.operations.post<T>(path,body);}
 issueCheckIn(local:boolean,id:string){return this.post<InviteGrant>(local,'/customer/businesses/'+key(id)+'/check-in/issue',{});}
 redeemCheckIn(local:boolean,id:string,code:string){return this.post<Receipt>(local,'/provider/businesses/'+key(id)+'/check-in/redeem',{code});}
}
export const RELATIONSHIP_PORT=new InjectionToken<RelationshipPort>('Relationship capability',{providedIn:'root',factory:()=>inject(HttpRelationshipPort)});
