import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { frames } from './frame-inventory';
@Component({selector:'pertime-frame-gallery',imports:[RouterLink],template:`
<main dir="rtl"><h1>مرجع و بازبینی طراحی پرتایم</h1><p>۶۳ خروجی تصویری اصلی؛ مسیرها پیشنهادی هستند و تأیید تطبیق بصری محسوب نمی‌شوند.</p><a routerLink="/">بازگشت به برنامه</a>
<nav aria-label="فیلتر فریم‌ها"><button type="button" (click)="group.set(0)" [attr.aria-pressed]="group()===0">همه</button><button type="button" (click)="group.set(1)" [attr.aria-pressed]="group()===1">خدمات‌دهنده</button><button type="button" (click)="group.set(2)" [attr.aria-pressed]="group()===2">مشتری</button></nav>
<section>@for(item of visible();track item.frame){<article><a [href]="url(item.frame)" target="_blank" rel="noopener"><img [src]="url(item.frame)" [alt]="'خروجی فیگما '+number(item.frame)" loading="lazy"></a><strong>فریم {{number(item.frame)}}</strong><small>{{number(item.width)}} × {{number(item.height)}}</small><a [href]="'#'+item.route" target="_blank" rel="noopener">باز کردن صفحه پیشنهادی</a><label><input type="checkbox" [checked]="reviewed().includes(item.frame)" (change)="toggle(item.frame)"> بررسی دستی این نشست</label></article>}</section><p role="status">بررسی دستی: {{number(reviewed().length)}} از ۶۳ — با بارگذاری مجدد پاک می‌شود.</p></main>`,styles:[`main{max-width:1100px;margin:auto;padding:16px;color:#1c263e}nav{display:flex;flex-wrap:wrap;gap:8px;margin:16px 0}button{font:inherit;min-height:44px;padding:8px;border:1px solid #ddd;background:white;border-radius:10px;color:inherit}button[aria-pressed=true]{background:#1c263e;color:white}section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,180px),1fr));gap:12px}article{display:grid;align-content:start;gap:8px;border:1px solid #ddd;border-radius:12px;padding:8px;text-align:center;min-width:0}img{width:100%;height:270px;object-fit:contain;object-position:top}label{font-size:12px;min-height:44px;display:flex;align-items:center;justify-content:center;gap:4px}a{overflow-wrap:anywhere;color:#006e6b}`]})
export class FrameGallery {
 readonly group=signal(0); readonly reviewed=signal<number[]>([]);
 readonly visible=computed(()=>frames.filter(i=>this.group()===0||(this.group()===1?i.frame<39:i.frame>=39)));
 readonly number=(n:number)=>new Intl.NumberFormat('fa-IR',{useGrouping:false}).format(n);
 url(frame:number){return `figma-reference/03.033${frame?'-'+frame:''}.png`;}
 toggle(frame:number){this.reviewed.update(items=>items.includes(frame)?items.filter(i=>i!==frame):[...items,frame]);}
}
