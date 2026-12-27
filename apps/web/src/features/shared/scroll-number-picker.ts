import { Component, Input, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { PreviewDialog } from './preview-dialog';
import { persianDigits } from './domain/persian-time-model';

@Component({
  selector:'pertime-scroll-number-picker',
  imports:[PreviewDialog],
  template:`
    <div class="number-label"><span>{{label}}</span>
      <button type="button" class="wheel-trigger" [attr.aria-label]="'انتخاب اسکرولی '+label" [attr.aria-description]="displayValue()" aria-haspopup="dialog" [attr.aria-expanded]="opened()" [class.unset]="control.value===null" [disabled]="disabled||control.disabled" (click)="open()">
        <span>{{displayValue()}}</span>
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
      </button>
    </div>
    @if(opened()){
      <pertime-preview-dialog [heading]="'انتخاب '+label" [sheet]="true" (dismissed)="opened.set(false)">
        <div class="pt-wheel-content">
          <p>با حرکت در فهرست، مقدار دلخواه را انتخاب کنید.</p>
          <select class="pt-wheel" size="5" [attr.aria-label]="'فهرست '+label" [value]="draft()" (change)="choose($any($event.target).value)">
            @for(n of values();track n){<option [value]="n" [selected]="n===draft()">{{optionLabel(n)}}</option>}
          </select>
          <div class="pt-wheel-summary">انتخاب شما: <strong>{{optionLabel(draft())}}</strong></div>
          <div class="pt-wheel-actions"><button type="button" data-pt-action="neutral" (click)="opened.set(false)">انصراف</button><button type="button" data-pt-action="primary" (click)="apply()" [disabled]="disabled||control.disabled">تأیید انتخاب</button></div>
        </div>
      </pertime-preview-dialog>
    }`,
  styles:[`:host{display:block;min-width:0}.number-label{display:grid;gap:6px;min-width:0}.number-label>span:first-child{font-size:13px;font-weight:550}.number-label .wheel-trigger{display:flex;align-items:center;justify-content:space-between;gap:10px;width:100%;min-width:0;min-height:44px;box-sizing:border-box;padding:9px 12px;border:1px solid #bacbd0;border-radius:16px;background:white;color:var(--pt-ink);font:inherit;font-size:14px;text-align:start}.number-label .wheel-trigger svg{width:20px;height:20px;flex:none;fill:none;stroke:#08736f;stroke-width:1.75;stroke-linecap:round;stroke-linejoin:round}.number-label .wheel-trigger.unset{color:var(--pt-muted)}.number-label .wheel-trigger:focus-visible{outline:2px solid #148c90;outline-offset:2px}.number-label .wheel-trigger:disabled{opacity:.5;cursor:not-allowed}`]
})
export class ScrollNumberPicker {
  @Input({required:true}) control!:FormControl<number|null>|FormControl<number>;
  @Input({required:true}) label='';
  @Input({required:true}) min=1;
  @Input({required:true}) max=3650;
  @Input() unit='';
  /** Optional explicit zero override, used for inherited scheduling duration. */
  @Input() defaultLabel='';
  @Input() disabled=false;
  readonly opened=signal(false);
  readonly draft=signal(1);
  readonly values=signal<number[]>([]);
  digits(n:number){return persianDigits(String(n));}
  optionLabel(value:number){return value===0&&this.defaultLabel?this.defaultLabel:this.digits(value)+(this.unit?' '+this.unit:'');}
  private valid(value:number|null):value is number{return typeof value==='number'&&Number.isInteger(value)&&(!!this.defaultLabel&&value===0||value>=this.min&&value<=this.max);}
  displayValue(){const value=this.control.value;return this.valid(value)?this.optionLabel(value):'انتخاب کنید';}
  open(){
    if(this.disabled||this.control.disabled)return;
    const value=this.control.value;
    const range=Array.from({length:this.max-this.min+1},(_,i)=>this.min+i);
    this.values.set(this.defaultLabel?[0,...range]:range);
    this.draft.set(this.valid(value)?value:this.defaultLabel?0:this.min);
    this.opened.set(true);
  }
  choose(raw:string){const value=Number(raw);if(this.valid(value))this.draft.set(value);}
  apply(){if(this.disabled||this.control.disabled)return;this.control.setValue(this.draft());this.control.markAsDirty();this.control.markAsTouched();this.opened.set(false);}
}
