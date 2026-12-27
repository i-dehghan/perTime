import { Component,Input,signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { minuteTime,persianDigits,persianTime,timeMinutes } from './domain/persian-time-model';
import { PreviewDialog } from './preview-dialog';
@Component({
  selector:'pertime-persian-time-picker',
  imports:[PreviewDialog],
  template:`<div class="picker" dir="rtl">
    <strong>{{label}}</strong>
    <button class="time-trigger" type="button" [disabled]="disabled||control.disabled" [attr.aria-label]="'انتخاب '+label" (click)="open()">
      <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 6v6l4 2"/></svg><span>{{display(control.value)}}</span><span aria-hidden="true">⌄</span>
    </button>
  </div>
  @if(opened()){
    <pertime-preview-dialog [heading]="'انتخاب '+label" [sheet]="true" (dismissed)="opened.set(false)">
      <div class="pt-wheel-content">
        <p>ساعت و دقیقه را در فهرست‌های اسکرولی انتخاب کنید.</p>
        <div class="parts"><label><span>ساعت</span><select class="pt-wheel" size="5" [attr.aria-label]="label+' (ساعت)'" [value]="draftHour()" (change)="setHour($any($event.target).value)">@for(h of hours;track h){<option [value]="h" [selected]="h===draftHour()">{{hourLabel(h)}}</option>}</select></label>
        <label><span>دقیقه</span><select class="pt-wheel" size="5" [attr.aria-label]="label+' (دقیقه)'" [value]="draftMinute()" (change)="setMinute($any($event.target).value)">@for(m of minutes;track m){<option [value]="m" [selected]="m===draftMinute()">{{digits(m)}}</option>}</select></label></div>
        <div class="pt-wheel-summary">انتخاب شما: <strong>{{display(draftHour()+':'+draftMinute())}}</strong></div>
        <div class="pt-wheel-actions"><button type="button" data-pt-action="neutral" (click)="opened.set(false)">انصراف</button><button type="button" data-pt-action="primary" (click)="apply()" [disabled]="disabled||control.disabled">تأیید انتخاب</button></div>
      </div>
    </pertime-preview-dialog>
  }`,
  styles:[`:host{display:block;min-width:0}.picker{display:grid;gap:6px}.picker strong{font-size:12px}.time-trigger{display:flex;align-items:center;justify-content:center;gap:6px;width:100%;min-width:0;min-height:44px;background:white;color:#1c263e;border:1px solid #c9d8e1;border-radius:12px;font:inherit;font-size:12px;padding:7px}.time-trigger svg{width:17px;height:17px;flex:none;fill:none;stroke:#08736f;stroke-width:1.6;stroke-linecap:round}.time-trigger:focus-visible{outline:2px solid #08736f;outline-offset:2px}.parts{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}.parts label{display:grid;grid-template-columns:minmax(0,1fr);justify-content:stretch;gap:5px;min-width:0}.parts span{font-size:13px;color:var(--pt-muted)}`]
})
export class PersianTimePicker{
  @Input({required:true}) control!:FormControl<string>;
  @Input({required:true}) label!:string;
  @Input() disabled=false;
  readonly hours=Array.from({length:24},(_,i)=>String(i).padStart(2,'0'));
  readonly minutes=Array.from({length:60},(_,i)=>String(i).padStart(2,'0'));
  readonly digits=persianDigits;
  readonly display=persianTime;
  readonly opened=signal(false);
  readonly draftHour=signal('09');
  readonly draftMinute=signal('00');
  hourLabel(h:string){return persianTime(h+':00').replace(':۰۰','');}
  open(){if(this.disabled||this.control.disabled)return;const value=this.control.value;this.draftHour.set(timeMinutes(value)<0?'09':value.slice(0,2));this.draftMinute.set(timeMinutes(value)<0?'00':value.slice(3,5));this.opened.set(true);}
  setHour(value:string){if(this.hours.includes(value))this.draftHour.set(value);}
  setMinute(value:string){if(this.minutes.includes(value))this.draftMinute.set(value);}
  apply(){if(this.disabled||this.control.disabled)return;this.control.setValue(minuteTime(Number(this.draftHour())*60+Number(this.draftMinute())));this.control.markAsDirty();this.control.markAsTouched();this.opened.set(false);}
}
