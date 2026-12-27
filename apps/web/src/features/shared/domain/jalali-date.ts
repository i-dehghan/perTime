export const jalaliFormat = new Intl.DateTimeFormat('fa-IR-u-ca-persian', {dateStyle:'long'});
const monthFormat = new Intl.DateTimeFormat('en-u-ca-persian', {year:'numeric',month:'numeric'});
export function isoDay(d:Date):string {return `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`;}
export function parseDay(value:string):Date|null {if(!/^\d{4}-\d{2}-\d{2}$/.test(value))return null;const d=new Date(value+'T12:00:00');return !Number.isNaN(d.getTime())&&isoDay(d)===value?d:null;}
export function shiftMonth(date:Date, direction:-1|1):Date {const d=new Date(date);const month=monthFormat.format(d);do{d.setDate(d.getDate()+direction);}while(monthFormat.format(d)===month);return d;}
export function monthCells(date:Date):(Date|null)[]{const d=new Date(date);d.setHours(12,0,0,0);const month=monthFormat.format(d);while(monthFormat.format(new Date(d.getFullYear(),d.getMonth(),d.getDate()-1,12))===month)d.setDate(d.getDate()-1);const result:(Date|null)[]=Array.from({length:(d.getDay()+1)%7},()=>null);while(monthFormat.format(d)===month){result.push(new Date(d));d.setDate(d.getDate()+1);}return result;}

/** Compare canonical civil dates; never compare localized Persian day numbers or UTC instants. */
export function dateInBounds(date:string,min='',max=''):boolean {
  return parseDay(date)!==null&&(!min||date>=min)&&(!max||date<=max);
}
export function boundedPickerDate(value:string,fallback:string,min='',max=''):Date {
  const preferred=parseDay(value)?value:fallback;
  return parseDay(min&&preferred<min?min:max&&preferred>max?max:preferred)??new Date();
}
