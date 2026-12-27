export type RecurrenceUnit='hour'|'day'|'month'|'year';
export const recurrenceUnits:readonly RecurrenceUnit[]=['hour','day','month','year'];
const labels:Record<RecurrenceUnit,string>={hour:'ساعت',day:'روز',month:'ماه',year:'سال'};
export function recurrenceUnit(value?:string|null):RecurrenceUnit{
  return recurrenceUnits.includes(value as RecurrenceUnit)?value as RecurrenceUnit:'day';
}
export function recurrenceLabel(value?:string|null):string{return labels[recurrenceUnit(value)];}
export function recurrenceMaximum(unit:RecurrenceUnit):number{return unit==='year'?10:unit==='month'?120:3650;}
export function validRecurrence(count:number|null,unit:RecurrenceUnit):count is number{
  return count!==null&&Number.isInteger(count)&&count>=1&&count<=recurrenceMaximum(unit);
}
