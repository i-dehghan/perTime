export type RelationshipRole='customer'|'provider';
export type RelationshipDecision='granted'|'rejected'|'revoked';
export interface InviteGrant {code:string;expiresUtc:string}
export interface CustomerRequest {relationshipId:string;businessId:string;businessName:string;state:string;requestedUtc:string}
export interface ProviderRequest {id:string;state:string;mobileHint:string;requestedUtc:string}
export interface BusinessSelection {id:string;name:string}
export interface Receipt {id:string;customerRelationshipId:string;displayName:string;redeemedUtc:string}
export function selectedBusiness(rows:readonly BusinessSelection[],requested:string):string{
 return rows.some(b=>b.id===requested)?requested:rows.length===1?rows[0].id:'';
}
