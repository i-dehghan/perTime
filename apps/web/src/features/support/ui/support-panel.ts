import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { SUPPORT_PORT } from '../infrastructure/http-support-port';
import type { Role,Ticket,Detail } from '../domain/support-records';

@Component({selector:'pertime-support-panel',imports:[RouterLink],templateUrl:'./support-panel.html',
 styles:[`:host{display:block;color:inherit}.support{display:grid;gap:12px;padding:12px}article,form{display:grid;gap:10px;border:1px solid #71829a;border-radius:12px;padding:12px}input,textarea,button{font:inherit;color:inherit;background:transparent;border:1px solid #71829a;border-radius:8px;padding:8px}textarea{width:100%;min-height:84px;box-sizing:border-box}button:disabled{opacity:.5}p{margin:0;white-space:pre-wrap;overflow-wrap:anywhere}p[role=alert]{color:#e06757}`]})
export class SupportPanel implements OnInit{
  readonly embedded=input(false);readonly explicitRole=input<Role|null>(null);
  private readonly route=inject(ActivatedRoute);private readonly port=inject(SUPPORT_PORT);
  readonly role=computed(()=>this.explicitRole()??(this.route.snapshot.data['role'] as Role));
  readonly tickets=signal<Ticket[]>([]);readonly detail=signal<Detail|null>(null);
  readonly busy=signal(false);readonly error=signal('');readonly notice=signal('');
  readonly subject=signal('');readonly body=signal('');readonly reply=signal('');
  readonly page=signal(1);readonly messagePage=signal(1);
  readonly createId=signal<string|null>(null);readonly replyId=signal<string|null>(null);
  readonly labels:Record<string,string>={open:'باز',in_progress:'در حال بررسی',resolved:'حل‌شده',closed:'بسته'};
  ngOnInit(){void this.load();}
  format(value:string){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeStyle:'short',timeZone:'Asia/Tehran'}).format(new Date(value));}
  private async refresh(){this.tickets.set(await this.port.tickets(this.role(),this.page()));}
  async load(){
    if(this.busy())return;this.busy.set(true);this.error.set('');
    try{await this.port.requireRole(this.role());await this.refresh();}
    catch{this.error.set('دریافت درخواست‌های پشتیبانی ناموفق بود.');}finally{this.busy.set(false);}
  }
  async changePage(step:number){if(this.busy()||this.page()+step<1)return;this.page.update(p=>p+step);await this.load();}
  async open(t:Ticket){if(this.busy()||this.replyId())return;this.messagePage.set(1);this.reply.set('');this.busy.set(true);this.error.set('');try{await this.openId(t.id);}catch{this.error.set('دریافت تیکت ناموفق بود.');}finally{this.busy.set(false);}}
  private async openId(id:string){this.detail.set(await this.port.detail(this.role(),id,this.messagePage()));}
  async changeMessagePage(step:number){const id=this.detail()?.ticket.id;if(!id||this.busy()||this.messagePage()+step<1)return;this.messagePage.update(p=>p+step);this.busy.set(true);try{await this.openId(id);}catch{this.error.set('دریافت پیام‌ها ناموفق بود.');}finally{this.busy.set(false);}}
  async create(){
    if(this.busy()||this.role()==='admin'||!this.subject().trim()||!this.body().trim())return;
    const requestId=this.createId()??crypto.randomUUID();this.createId.set(requestId);this.busy.set(true);this.error.set('');
    try{const t=await this.port.create(this.role(),requestId,this.subject(),this.body());this.createId.set(null);this.subject.set('');this.body.set('');await this.refresh();await this.openId(t.id);this.notice.set('تیکت ثبت شد.');}
    catch{this.error.set('ثبت تیکت ناموفق بود؛ برای تکرار همین درخواست دوباره تلاش کنید.');}finally{this.busy.set(false);}
  }
  async sendReply(){
    const id=this.detail()?.ticket.id;if(!id||this.busy()||!this.reply().trim())return;
    const requestId=this.replyId()??crypto.randomUUID();this.replyId.set(requestId);this.busy.set(true);this.error.set('');
    try{await this.port.reply(this.role(),id,requestId,this.reply());this.replyId.set(null);this.reply.set('');await this.openId(id);await this.refresh();}
    catch{this.error.set('ثبت پاسخ ناموفق بود؛ برای تکرار همین پاسخ دوباره تلاش کنید.');}finally{this.busy.set(false);}
  }
  async status(state:string){
    const id=this.detail()?.ticket.id;if(!id||this.busy()||this.replyId())return;
    this.busy.set(true);this.error.set('');try{await this.port.status(this.role(),id,state);await this.openId(id);await this.refresh();}catch{this.error.set('تغییر وضعیت ناموفق بود.');}finally{this.busy.set(false);}
  }
}
