export type RelationshipRole='customer'|'provider';
export type RelationshipDecision='granted'|'rejected'|'revoked';
export interface InviteGrant {code:string;expiresUtc:string}
export interface CustomerRequest {relationshipId:string;businessId:string;businessName:string;state:string;requestedUtc:string;direction?:"provider"|"customer"}
export interface ProviderRequest {id:string;state:string;mobileHint:string;requestedUtc:string;direction?:"provider"|"customer"}
export interface BusinessSelection {id:string;name:string}
export interface Receipt {id:string;customerRelationshipId:string;displayName:string;redeemedUtc:string}
export function selectedBusiness(rows:readonly BusinessSelection[],requested:string):string{
 return rows.some(b=>b.id===requested)?requested:rows.length===1?rows[0].id:'';
}

export function validRelationshipId(local:boolean,id:string):boolean{
 return local ? /^[1-9]\d{0,9}$/.test(id)&&Number(id)<=2147483647 : /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(id)&&id!=='00000000-0000-0000-0000-000000000000';
}
