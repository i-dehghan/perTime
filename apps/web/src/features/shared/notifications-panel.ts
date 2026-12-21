import { Component,computed,inject,signal } from '@angular/core';
import { ReactiveFormsModule,FormControl } from '@angular/forms';
import { ActivatedRoute,RouterLink } from '@angular/router';
import { WorkspaceApi } from '../live/workspace-api';
import { PreviewNav } from './preview-nav';
import { parseDay,jalaliFormat } from '../design-preview/jalali-date';
interface Notice {id:number;kind:string;action:string;businessName:string;service:string;date:string;createdUtc:string;isRead:boolean}
@Component({selector:'pertime-notifications-panel',imports:[ReactiveFormsModule,RouterLink,PreviewNav],templateUrl:'./notifications-panel.html',styles:[`:host{display:block;color:#1c263e}main{max-width:480px;margin:auto;padding:16px 16px 100px;display:grid;gap:12px}article,form{padding:12px;border:1px solid #d5e0e0;border-radius:12px;display:grid;gap:8px}article.unread{border-color:#1bc5bd}button,input{font:inherit;border:1px solid #9bb9b8;border-radius:8px;padding:8px;background:transparent;color:inherit}button:disabled{opacity:.5}p{margin:0}p[role=alert]{color:#b43e30}`]})
export class NotificationsPanel {
 private readonly api=inject(WorkspaceApi);
 readonly role=inject(ActivatedRoute).snapshot.data['role'] as 'customer'|'provider';
 readonly busy=signal(false);readonly error=signal('');readonly connected=signal(false);readonly notices=signal<Notice[]>([]);readonly onlyUnread=signal(false);
 readonly enabled=new FormControl(true,{nonNullable:true});readonly days=new FormControl(3,{nonNullable:true});
 readonly labels:Record<string,string>={created:'درخواست نوبت جدید',rescheduled:'تغییر نوبت',accepted:'تأیید نوبت',rejected:'رد درخواست',cancelled:'لغو نوبت',due:'یادآوری موعد مراجعه'};
 readonly visible=computed(()=>this.notices().filter(n=>!this.onlyUnread()||!n.isRead));readonly count=computed(()=>this.notices().filter(n=>!n.isRead).length);
 readonly number=new Intl.NumberFormat('fa-IR');
 constructor(){void this.load();}
 format(d:string){const date=parseDay(d);return date?jalaliFormat.format(date):'—';}
 async load(){if(this.busy())return;this.busy.set(true);this.error.set('');try{const status=await this.api.status();if(!status.workspace){this.connected.set(false);return;}this.connected.set(true);this.notices.set(await this.api.get<Notice[]>('/notifications'));if(this.role==='customer'){const p=await this.api.get<{enabled:boolean;days:number}>('/customer/reminder-preferences');this.enabled.setValue(p.enabled);this.days.setValue(p.days);}}catch{this.error.set('سرویس اعلان‌ها در دسترس نیست؛ ورود خود را بررسی کنید.');}finally{this.busy.set(false);}}
 async simulate(){await this.mutate('/notifications/simulate',{});}
 async mark(n:Notice){if(!n.isRead)await this.mutate('/notifications/'+n.id+'/read',{});}
 async preferences(){const days=this.days.value;if(Number.isInteger(days)&&days>=1&&days<=30)await this.mutate('/customer/reminder-preferences',{enabled:this.enabled.value,days});}
 private async mutate(path:string,body:object){if(this.busy()||!this.connected())return;this.busy.set(true);this.error.set('');try{await this.api.post(path,body);this.notices.set(await this.api.get<Notice[]>('/notifications'));}catch{this.error.set('ثبت یا دریافت اعلان ناموفق بود.');}finally{this.busy.set(false);}}
}
