import {Component, Input, OnInit, Output, EventEmitter, DestroyRef, inject, computed, signal} from '@angular/core';
import {FormControl} from '@angular/forms';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {isoDay, parseDay, monthCells, shiftMonth, jalaliFormat, dateInBounds, boundedPickerDate} from '../shared/domain/jalali-date';
import { tehranClock } from '../shared/domain/persian-time-model';
@Component({selector:'pertime-jalali-picker',template:`<section class="picker" dir="rtl" [attr.aria-label]="label"><strong>{{label}}</strong>@if(!inline){<button type="button" class="value" (click)="toggle()" [disabled]="control.disabled" [attr.aria-expanded]="expanded()">{{display()}}</button>}@if(inline||expanded()){<div class="head"><button type="button" [disabled]="!canMove(-1)" (click)="move(-1)" aria-label="ماه قبل" title="ماه قبل"><svg viewBox="0 0 24 24"><path d="m9 6 6 6-6 6"/></svg></button><strong>{{title()}}</strong><button type="button" [disabled]="!canMove(1)" (click)="move(1)" aria-label="ماه بعد" title="ماه بعد"><svg viewBox="0 0 24 24"><path d="m15 6-6 6 6 6"/></svg></button></div><div class="grid">@for(w of weekdays;track w){<small>{{w}}</small>}@for(d of cells();track $index){@if(d){<button type="button" [disabled]="disabled(d)" [attr.aria-pressed]="control.value===key(d)" [attr.aria-current]="key(d)===today()?'date':null" [attr.aria-label]="format(d)" [attr.data-date]="key(d)" (click)="pick(d)">{{day(d)}}</button>}@else{<span></span>}}</div>@if(optional){<button type="button" [disabled]="control.disabled" (click)="clear()">حذف تاریخ</button>}}</section>`,styles:[`:host{display:block}.picker{display:grid;gap:8px}.value,.head button,.grid button{font:inherit;background:white;color:#1c263e;border:1px solid #ddd;border-radius:10px;min-height:44px}.head,.grid{display:grid;align-items:center;text-align:center;gap:4px}.head{grid-template-columns:44px 1fr 44px}.grid{grid-template-columns:repeat(7,minmax(0,1fr))}.grid button{min-inline-size:0;padding:2px}.grid button:not(:disabled){background:#effaf8;border-color:#96d8d2}.grid button:not(:disabled)[aria-pressed=true]{background:#1c263e;color:white;border-color:#1c263e}.grid button[aria-current=date]:not(:disabled){font-weight:700;outline:1px solid #08736f;outline-offset:-2px}.grid button:disabled{background:#f1f3f5;color:#8b929b;border-color:#e4e6e9;opacity:1;cursor:not-allowed}.head button:disabled{color:#8b929b;opacity:.5;cursor:not-allowed}svg{width:24px;fill:none;stroke:currentColor;stroke-width:1.6}`]})
export class JalaliPicker implements OnInit {
 @Input({required:true}) control!:FormControl<string>;
 @Input({required:true}) label!:string;
 @Input() optional=false; @Input() max=''; @Input() min=''; @Input() inline=false;
 @Output() dateSelected=new EventEmitter<string>();
 private readonly destroyRef=inject(DestroyRef);
 readonly expanded=signal(false);readonly cursor=signal(new Date());readonly weekdays=['ش','ی','د','س','چ','پ','ج'];
 readonly cells=computed(()=>monthCells(this.cursor()));readonly title=computed(()=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{year:'numeric',month:'long'}).format(this.cursor()));
 today(){return tehranClock(new Date()).date;}
 private initialCursor(value:string){return boundedPickerDate(value,this.today(),this.min,this.max);}
 toggle(){if(!this.expanded())this.cursor.set(this.initialCursor(this.control.value));this.expanded.update(v=>!v);}
 ngOnInit(){this.cursor.set(this.initialCursor(this.control.value));this.control.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(value=>this.cursor.set(this.initialCursor(value)));}
 readonly key=isoDay;readonly format=(d:Date)=>jalaliFormat.format(d);readonly day=(d:Date)=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{day:'numeric'}).format(d);
 display(){const d=parseDay(this.control.value);return d?this.format(d):'انتخاب تاریخ شمسی';}
 disabled(d:Date){return this.control.disabled||!dateInBounds(isoDay(d),this.min,this.max);}
 canMove(dir:-1|1){return !this.control.disabled&&monthCells(shiftMonth(this.cursor(),dir)).some(d=>d!==null&&!this.disabled(d));}
 move(dir:-1|1){if(!this.canMove(dir))return;this.cursor.set(shiftMonth(this.cursor(),dir));}
 pick(d:Date){if(this.disabled(d))return;this.control.setValue(isoDay(d));this.dateSelected.emit(isoDay(d));this.control.markAsDirty();this.control.markAsTouched();this.expanded.set(false);}
 clear(){if(!this.optional||this.control.disabled)return;this.control.setValue('');this.dateSelected.emit('');this.control.markAsDirty();this.control.markAsTouched();this.expanded.set(false);}
}
