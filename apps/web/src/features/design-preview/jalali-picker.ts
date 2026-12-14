import {Component, Input, OnInit, computed, signal} from '@angular/core';
import {FormControl} from '@angular/forms';
import {isoDay, parseDay, monthCells, shiftMonth, jalaliFormat} from './jalali-date';
@Component({selector:'pertime-jalali-picker',template:`<section class="picker" dir="rtl" [attr.aria-label]="label"><strong>{{label}}</strong><button type="button" class="value" (click)="expanded.set(!expanded())" [attr.aria-expanded]="expanded()">{{display()}}</button>@if(expanded()){<div class="head"><button type="button" (click)="move(-1)" aria-label="ماه قبل"><svg viewBox="0 0 24 24"><path d="m9 6 6 6-6 6"/></svg></button><strong>{{title()}}</strong><button type="button" (click)="move(1)" aria-label="ماه بعد"><svg viewBox="0 0 24 24"><path d="m15 6-6 6 6 6"/></svg></button></div><div class="grid">@for(w of weekdays;track w){<small>{{w}}</small>}@for(d of cells();track $index){@if(d){<button type="button" [disabled]="disabled(d)" [attr.aria-pressed]="control.value===key(d)" [attr.aria-label]="format(d)" (click)="pick(d)">{{day(d)}}</button>}@else{<span></span>}}</div>@if(optional){<button type="button" (click)="clear()">حذف تاریخ</button>}}</section>`,styles:[`:host{display:block}.picker{display:grid;gap:8px}.value,.head button,.grid button{font:inherit;background:white;color:#1c263e;border:1px solid #ddd;border-radius:10px;min-height:44px}.head,.grid{display:grid;align-items:center;text-align:center;gap:4px}.head{grid-template-columns:44px 1fr 44px}.grid{grid-template-columns:repeat(7,minmax(0,1fr))}.grid button[aria-pressed=true]{background:#1c263e;color:white}.grid button:disabled{opacity:.35}svg{width:24px;fill:none;stroke:currentColor;stroke-width:1.6}`]})
export class JalaliPicker implements OnInit {
 @Input({required:true}) control!:FormControl<string>;
 @Input({required:true}) label!:string;
 @Input() optional=false; @Input() max=''; @Input() min='';
 readonly expanded=signal(false);readonly cursor=signal(new Date());readonly weekdays=['ش','ی','د','س','چ','پ','ج'];
 readonly cells=computed(()=>monthCells(this.cursor()));readonly title=computed(()=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{year:'numeric',month:'long'}).format(this.cursor()));
 ngOnInit(){this.cursor.set(parseDay(this.control.value)??new Date());}
 readonly key=isoDay;readonly format=(d:Date)=>jalaliFormat.format(d);readonly day=(d:Date)=>new Intl.DateTimeFormat('fa-IR-u-ca-persian',{day:'numeric'}).format(d);
 display(){const d=parseDay(this.control.value);return d?this.format(d):'انتخاب تاریخ شمسی';}
 disabled(d:Date){const key=isoDay(d);return (!!this.max&&key>this.max)||(!!this.min&&key<this.min);}
 move(dir:-1|1){this.cursor.set(shiftMonth(this.cursor(),dir));}
 pick(d:Date){if(this.disabled(d))return;this.control.setValue(isoDay(d));this.control.markAsDirty();this.expanded.set(false);}
 clear(){this.control.setValue('');this.expanded.set(false);}
}
