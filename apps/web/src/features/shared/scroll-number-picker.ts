import { Component, Input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { PreviewDialog } from './preview-dialog';
import { persianDigits } from './persian-time-model';

@Component({
  selector:'pertime-scroll-number-picker',
  imports:[ReactiveFormsModule,PreviewDialog],
  template:`
    <div class="number-label"><span>{{label}}</span>
      <span class="number-row">
        <input type="number" inputmode="numeric" [formControl]="control" [min]="min" [max]="max" step="1" required [attr.aria-label]="label">
        <button type="button" class="wheel-trigger" data-pt-action="neutral" [attr.aria-label]="'انتخاب اسکرولی '+label" [disabled]="disabled||control.disabled" (click)="open()">انتخاب <span aria-hidden="true">⌄</span></button>
      </span>
    </div>
    @if(opened()){
      <pertime-preview-dialog [heading]="'انتخاب '+label" [sheet]="true" (dismissed)="opened.set(false)">
        <div class="pt-wheel-content">
          <p>با حرکت در فهرست، مقدار دلخواه را انتخاب کنید.</p>
          <select class="pt-wheel" size="5" [attr.aria-label]="'فهرست '+label" [value]="draft()" (change)="choose($any($event.target).value)">
            @for(n of values();track n){<option [value]="n" [selected]="n===draft()">{{digits(n)}} {{unit}}</option>}
          </select>
          <div class="pt-wheel-summary">انتخاب شما: <strong>{{digits(draft())}} {{unit}}</strong></div>
          <div class="pt-wheel-actions"><button type="button" data-pt-action="neutral" (click)="opened.set(false)">انصراف</button><button type="button" data-pt-action="primary" (click)="apply()" [disabled]="disabled||control.disabled">تأیید انتخاب</button></div>
        </div>
      </pertime-preview-dialog>
    }`,
  styles:[`:host{display:block;min-width:0}.number-label{display:grid;gap:6px;min-width:0}.number-row{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:8px;align-items:center}.number-row input{width:100%;min-width:0;box-sizing:border-box;min-height:44px}.wheel-trigger{white-space:nowrap}.number-label>span:first-child{font-size:13px;font-weight:550}`]
})
export class ScrollNumberPicker {
  @Input({required:true}) control!:FormControl<number|null>|FormControl<number>;
  @Input({required:true}) label='';
  @Input({required:true}) min=1;
  @Input({required:true}) max=3650;
  @Input() unit='';
  @Input() disabled=false;
  readonly opened=signal(false);
  readonly draft=signal(1);
  readonly values=signal<number[]>([]);
  digits(n:number){return persianDigits(String(n));}
  open(){
    if(this.disabled||this.control.disabled)return;
    const value=this.control.value;
    this.values.set(Array.from({length:this.max-this.min+1},(_,i)=>this.min+i));
    this.draft.set(typeof value==='number'&&Number.isInteger(value)&&value>=this.min&&value<=this.max?value:this.min);
    this.opened.set(true);
  }
  choose(raw:string){const value=Number(raw);if(Number.isInteger(value)&&value>=this.min&&value<=this.max)this.draft.set(value);}
  apply(){if(this.disabled||this.control.disabled)return;this.control.setValue(this.draft());this.control.markAsDirty();this.control.markAsTouched();this.opened.set(false);}
}
