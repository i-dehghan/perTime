export function toggleSaved(items: readonly string[], id: string): string[] {
  return items.includes(id) ? items.filter(x=>x!==id) : [...items,id];
}
export interface WorkInterval {enabled:boolean;start:string;end:string;second:boolean;start2:string;end2:string;}
export function validWorkHours(days: readonly WorkInterval[]): boolean {
  const valid=(s:string)=>/^([01]\d|2[0-3]):[0-5]\d$/.test(s);
  return days.length===7 && days.every(d=>!d.enabled || (valid(d.start)&&valid(d.end)&&d.start<d.end&&(!d.second||(valid(d.start2)&&valid(d.end2)&&d.start2<d.end2&&d.end<=d.start2))));
}
