import { Component,Input } from '@angular/core';
import { FormControl } from '@angular/forms';
import { minuteTime,persianDigits,persianTime,timeMinutes } from './persian-time-model';
@Component({
  selector:'pertime-persian-time-picker',
  template:`<div class="picker" dir="rtl" [attr.aria-label]="label">
    <strong>{{label}}</strong>
    <div class="parts"><label><span>ساعت</span><select [attr.aria-label]="label+' (ساعت)'" [value]="hour()" [disabled]="control.disabled" (change)="setHour($any($event.target).value)">@for(h of hours;track h){<option [value]="h" [selected]="h===hour()">{{hourLabel(h)}}</option>}</select></label>
    <label><span>دقیقه</span><select [attr.aria-label]="label+' (دقیقه)'" [value]="minute()" [disabled]="control.disabled" (change)="setMinute($any($event.target).value)">@for(m of minutes;track m){<option [value]="m" [selected]="m===minute()">{{digits(m)}}</option>}</select></label></div>
  </div>`,
  styles:[`:host{display:block;min-width:0}.picker{display:grid;gap:6px}.parts{display:grid;grid-template-columns:minmax(0,2fr) minmax(0,1fr);gap:6px}.parts label{display:grid;gap:4px;min-width:0}.parts span{font-size:.8rem;color:#59697a}.parts select{width:100%;min-width:0;min-height:44px;background:white;color:#1c263e;border:1px solid #d5e0e0;border-radius:10px;font:inherit;padding:5px}`]
})
export class PersianTimePicker{
  @Input({required:true}) control!:FormControl<string>;
  @Input({required:true}) label!:string;
  readonly hours=Array.from({length:24},(_,i)=>String(i).padStart(2,'0'));
  readonly minutes=Array.from({length:60},(_,i)=>String(i).padStart(2,'0'));
  readonly digits=persianDigits;
  hour(){return timeMinutes(this.control.value)<0?'09':this.control.value.slice(0,2);}
  minute(){return timeMinutes(this.control.value)<0?'00':this.control.value.slice(3,5);}
  hourLabel(h:string){return persianTime(h+':00').replace(':۰۰','');}
  setHour(value:string){if(this.hours.includes(value))this.set(value,this.minute());}
  setMinute(value:string){if(this.minutes.includes(value))this.set(this.hour(),value);}
  private set(h:string,m:string){this.control.setValue(minuteTime(Number(h)*60+Number(m)));this.control.markAsDirty();this.control.markAsTouched();}
}
