export interface TimeRange {start:string;end:string}
export function persianDigits(value:string):string{return value.replace(/[0-9]/g,d=>'۰۱۲۳۴۵۶۷۸۹'[Number(d)]);}
export function timeMinutes(value:string):number {
  if(!/^(?:[01]\d|2[0-3]):[0-5]\d$/.test(value))return -1;
  return Number(value.slice(0,2))*60+Number(value.slice(3,5));
}
export function minuteTime(minutes:number):string{return String(Math.floor(minutes/60)).padStart(2,'0')+':'+String(minutes%60).padStart(2,'0');}
export function persianTime(value:string):string {
  const minutes=timeMinutes(value.slice(0,5));if(minutes<0)return '—';
  const h=Math.floor(minutes/60),m=minutes%60;
  const period=h===0?'نیمه‌شب':h<6?'بامداد':h<12?'صبح':h<14?'ظهر':h<18?'بعدازظهر':'شب';
  return persianDigits(String(h%12||12)+':'+String(m).padStart(2,'0'))+' '+period;
}
export function tehranClock(now:Date):{date:string;minute:number}{
  const parts=new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Tehran',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).formatToParts(now);
  const get=(part:string)=>parts.find(p=>p.type===part)?.value??'';
  return {date:get('year')+'-'+get('month')+'-'+get('day'),minute:Number(get('hour'))*60+Number(get('minute'))};
}
/** A quarter-hour is a convenient selection grid, not a duration policy. Include exact interval
 * boundaries and an existing edited minute, and suggest thirty minutes (or the remaining interval). */
function points(start:number,end:number):number[]{
  if(start>=end)return [];
  const output=[start];
  for(let m=Math.ceil((start+1)/15)*15;m<end;m+=15)output.push(m);
  return [...output,end];
}
export function startTimes(ranges:TimeRange[],selected=''):string[]{
  const starts=ranges.flatMap(r=>points(timeMinutes(r.start),timeMinutes(r.end)).slice(0,-1).filter(m=>m>=0));
  const previous=timeMinutes(selected);
  if(previous>=0&&ranges.some(r=>r.start<=selected&&selected<r.end))starts.push(previous);
  return [...new Set(starts)].sort((a,b)=>a-b).map(minuteTime);
}
export function endTimes(ranges:TimeRange[],start:string,selected=''):string[]{
  const startMinute=timeMinutes(start);
  const range=ranges.find(r=>r.start<=start&&start<r.end);
  if(!range||startMinute<0)return [];
  const closing=timeMinutes(range.end);
  const ends=points(startMinute,closing).slice(1);
  if(selected>start&&selected<=range.end&&timeMinutes(selected)>=0)ends.push(timeMinutes(selected));
  if(closing>startMinute)ends.push(Math.min(closing,startMinute+30));
  return [...new Set(ends)].sort((a,b)=>a-b).map(minuteTime);
}
export function suggestedEnd(ranges:TimeRange[],start:string):string {
  const range=ranges.find(r=>r.start<=start&&start<r.end);
  return range?minuteTime(Math.min(timeMinutes(start)+30,timeMinutes(range.end))):'';
}
export function validTimeRange(ranges:TimeRange[],start:string,end:string):boolean{
  return timeMinutes(start)>=0&&timeMinutes(end)>=0&&start<end&&ranges.some(r=>r.start<=start&&end<=r.end);
}

/** Candidate starts anchored to each work shift. Keep occupied candidates visible;
 * the service-specific server availability determines whether each is selectable. */
export function bookingCandidates(ranges:TimeRange[],step:number,duration:number):TimeRange[] {
  if(!Number.isInteger(step)||step<5||step>240||!Number.isInteger(duration)||duration<5||duration>240)return [];
  const output:TimeRange[]=[];
  for(const range of ranges){
    const from=timeMinutes(range.start),to=timeMinutes(range.end);
    for(let start=from;start>=0&&start+duration<=to;start+=step)output.push({start:minuteTime(start),end:minuteTime(start+duration)});
  }
  return output;
}

/** The owner's own active appointments block overlaps regardless of the business
 * capacity. A server refresh is still authoritative for every other customer's slots. */
export function overlapsOwnBooking(date:string,slot:TimeRange,bookings:({id:string|number;date:string;status:string}&TimeRange)[],excluding:string|number|null=null):boolean {
  return bookings.some(b=>b.id!==excluding&&b.date===date&&(b.status==='pending'||b.status==='accepted')&&b.start<slot.end&&b.end>slot.start);
}
