import type { RecurrenceUnit } from '../../recurrence/domain/service-recurrence';
import type { DailyActivity,StatusCount } from './dashboard-records';
export type AdminId=number|string;
export interface AdminCategory{id:AdminId;name:string;parentId?:AdminId|null;defaultIntervalDays?:number|null;}
export interface AdminField{id:AdminId;categoryId:AdminId;label:string;type:string;required:boolean;options:string[];}
export interface Row{id:number|string;name:string;detail:string;status:string;date:string;recurrenceUnit?:RecurrenceUnit|null}
export interface AdminBusiness extends Row {categoryId:AdminId|null;categoryName:string;ownerName:string;ownerHint:string;province:string;city:string;address:string;activeServices:number}
export interface BusinessData {id:AdminId;name:string;categoryId:AdminId|null;categoryName:string;ownerName:string;ownerHint:string;province:string;city:string;address:string;status:string;activeServices:number}
export interface FinancialReport{from:string;through:string;asOfUtc:string;walletBalanceRial:string;reservedRial:string;availableRial:string;smsSettledRial:string;currentTariffRial:string|null;verifiedFunding:{gateway:string;purpose:string;count:number;amountRial:string}[];smsStates:{state:string;count:number}[];smsAttemptCount:number;smsRows:{id:string;business:string;state:string;chargeRial:string;createdUtc:string;completedUtc:string|null;lastStatusCode:number|null}[];page:number;size:number;}
export interface Summary{customers:number;businesses:number;visits:number;bookings:number;series:DailyActivity[];statuses:StatusCount[];cities:StatusCount[];recent:Row[]}
