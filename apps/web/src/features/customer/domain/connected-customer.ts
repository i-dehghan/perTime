export type RowId=number|string;
export interface Business { id:RowId; name:string; categoryId:RowId; categoryName:string; city:string; address:string; latitude?:number|null; longitude?:number|null; enabled:boolean; weekdays:number;isSaved?:boolean;hasPhoto?:boolean;mainCategoryId?:string|null;mainCategoryName?:string|null }
export interface History { id:RowId; businessId:RowId; serviceId:RowId; service:string; date:string; baseDue:string; nextDate:string; suggestedDue:string; customerOverride:string|null; effectiveDue:string; customFields:{id:RowId;label:string;value:string}[]; remindersEnabled?:boolean; recurringActive?:boolean; visitedAtUtc?:string|null; baseDueAtUtc?:string|null; providerDueAtUtc?:string|null; suggestedDueAtUtc?:string|null; effectiveDueAtUtc?:string|null }
export interface BusinessSchedule {workIntervals:{weekday:number;ordinal:number;start:string;end:string}[];holidays:string[]}
export interface CustomerData { businesses:Business[]; visits:History[] }
export interface Preferences {weekdays:number;enabled:boolean;leadDays:number|null;smsEnabled:boolean}
export interface CustomerBusinessDetails {schedule:BusinessSchedule;services:{id:RowId;name:string}[];preferences:Preferences|null;}
