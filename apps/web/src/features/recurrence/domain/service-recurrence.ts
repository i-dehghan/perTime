import { minuteTime, persianTime, tehranClock } from '../../shared/domain/persian-time-model';

export * from './recurrence-config';
export function recurrenceClock(utc?:string|null):string{
  if(!utc)return '';
  const d=new Date(utc);
  return Number.isNaN(d.getTime())?'':persianTime(minuteTime(tehranClock(d).minute));
}
export function isRecurrenceUpcoming(date:string,utc:string|null|undefined,now:Date):boolean{
  return utc?Date.parse(utc)>=now.getTime():date>=tehranClock(now).date;
}
