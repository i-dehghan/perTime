export interface Notice {id:number|string;message?:string;kind:string;action:string;businessName:string;service:string;date:string;createdUtc:string;isRead:boolean}
export interface ReminderPreference {enabled:boolean;amount:number;unit:'hours'|'days';smsEnabled:boolean;pushEnabled:boolean}
export interface PushConfiguration {enabled:boolean;publicKey:string|null}
export interface RecurringNoticePreference {enabled:boolean;days:number}
export function normalizeNotice(row:{id:string;kind:string;message:string;createdUtc:string;readUtc:string|null}):Notice {
  return {id:row.id,kind:row.kind,action:row.kind==='recurring_due'?'due':row.kind.replace(/^booking_(customer|provider)_/,''),message:row.message,businessName:'',service:'',date:row.createdUtc,createdUtc:row.createdUtc,isRead:row.readUtc!==null};
}
export function validReminderAmount(amount:number,unit:ReminderPreference['unit']):boolean{
  return Number.isInteger(amount)&&amount>=1&&amount<=(unit==='days'?30:720);
}
export function reminderPreference(enabled:boolean,amount:number,unit:ReminderPreference['unit'],smsEnabled:boolean,pushEnabled:boolean):ReminderPreference{
  if(!validReminderAmount(amount,unit))throw new RangeError('Invalid reminder amount');
  return {enabled,amount,unit,smsEnabled:enabled&&smsEnabled,pushEnabled:enabled&&pushEnabled};
}
