export type Role='customer'|'provider'|'admin';
export interface Ticket {id:string;subject:string;status:string;requesterRole:string;createdUtc:string;updatedUtc:string}
export interface Message {id:string;actorRole:string;body:string;createdUtc:string}
export interface Detail {ticket:Ticket;messages:Message[]}
