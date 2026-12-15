import { signal } from '@angular/core';
import type { Client, ServiceVisit } from './provider-client-model';

interface PreviewVisit { id:number; date:Date; time:string; status:'active'|'cancelled'; }
interface PreviewTicket { id:number; subject:string; messages:string[]; }
// In-memory preview only. No account data or network requests.
export const previewVisits=signal<PreviewVisit[]>([0,3,7,10].map((offset,index)=>({id:index+1,date:new Date(Date.now()+offset*86400000),time:'10:00',status:'active'})));
export const previewTickets=signal<PreviewTicket[]>([]);
export const previewReminder=signal({enabled:true,days:3});
export const providerClients = signal<Client[]>([{id:1,name:'مشتری نمونه ۱',mobile:'',confirmed:false},{id:2,name:'مشتری نمونه ۲',mobile:'',confirmed:false}]);
export const providerVisits = signal<ServiceVisit[]>([]);
let nextClientId=3;
let nextServiceVisitId=1;
export const allocateClientId=()=>nextClientId++;
export const allocateServiceVisitId=()=>nextServiceVisitId++;
interface LedgerEntry { id:number; amount:number; date:Date; kind:'credit'|'sms'; }
export const ledger=signal<LedgerEntry[]>([]);
export const bookingRequests=signal([{id:1,name:'مشتری نمونه ۱',date:new Date(Date.now()+86400000),time:'۱۰:۰۰',state:'pending'},{id:2,name:'مشتری نمونه ۲',date:new Date(Date.now()+172800000),time:'۱۱:۳۰',state:'pending'}]);
export const workHours=signal<{enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string}[]>(Array.from({length:7},()=>({enabled:false,start:'09:00',end:'13:00',second:false,start2:'15:00',end2:'18:00'})));
export const businessDraft = signal<Record<string,string>>({});
export const businessCategory = signal('');
export const customerCategory = signal('2');
export const businessServices = signal<string[]>([]);
export const chatThreads = signal<Record<string,string[]>>({});
export const customerDraft=signal<Record<string,string>>({});
export const savedCategories=signal<string[]>([]);
export const customerReviews=signal<{id:number;name:string;stars:number;comment:string}[]>([]);
let nextDemoId=100;
export const allocateDemoId=()=>nextDemoId++;
