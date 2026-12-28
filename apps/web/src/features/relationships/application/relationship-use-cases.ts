import { selectedBusiness,validRelationshipId,type RelationshipRole,type RelationshipDecision,type BusinessSelection,type CustomerRequest,type ProviderRequest,type InviteGrant,type Receipt } from '../domain/relationships';
import { validInviteCode } from '../domain/membership-invite-model';
export interface RelationshipPort {
 localAcceptance():Promise<boolean>;
 requireRole(role:RelationshipRole):Promise<void>;
 businesses(local:boolean,role:RelationshipRole):Promise<BusinessSelection[]>;
 customerRequests(local:boolean):Promise<CustomerRequest[]>;
 providerRequests(local:boolean,id:string):Promise<ProviderRequest[]>;
 requestRelationship(local:boolean,id:string,mobile:string):Promise<void>;
 requestByCustomer(local:boolean,business:string):Promise<void>;
 issueInvitation(local:boolean,id:string):Promise<InviteGrant>;
 redeemInvitation(local:boolean,code:string):Promise<void>;
 providerDecide(local:boolean,business:string,id:string,state:RelationshipDecision):Promise<void>;
 decide(local:boolean,id:string,state:RelationshipDecision):Promise<void>;
 issueCheckIn(local:boolean,id:string):Promise<InviteGrant>;
 redeemCheckIn(local:boolean,id:string,code:string):Promise<Receipt>;
}
export class RelationshipUseCases{
 private readonly port:RelationshipPort;
 constructor(port:RelationshipPort){this.port=port;}
 async open(role:RelationshipRole){
   const local=await this.port.localAcceptance();await this.port.requireRole(role);return local;
 }
 async select(local:boolean,role:RelationshipRole,requested:string){
   const rows=await this.port.businesses(local,role);return {rows,selected:selectedBusiness(rows,requested)};
 }
 requestMembership(local:boolean,business:string){
   if(!validRelationshipId(local,business))throw new Error('Invalid business identifier');
   return this.port.requestByCustomer(local,business);
 }
 decide(local:boolean,role:RelationshipRole,id:string,state:RelationshipDecision,business:string){
   if(!validRelationshipId(local,id)||!["granted","rejected","revoked"].includes(state))throw new Error('Invalid membership decision');
   if(role==='provider'){
     if(!validRelationshipId(local,business)||state==='revoked')throw new Error('Invalid provider decision');
     return this.port.providerDecide(local,business,id,state);
   }
   return this.port.decide(local,id,state);
 }
 async issueInvitation(local:boolean,id:string){
   const data=await this.port.issueInvitation(local,id);
   if(!validInviteCode(data.code)||!Number.isFinite(Date.parse(data.expiresUtc)))throw new Error('Invalid invitation');
   return data;
 }
 redeemInvitation(local:boolean,code:string){
   if(!validInviteCode(code))throw new Error('Invalid invitation');
   return this.port.redeemInvitation(local,code);
 }
}
