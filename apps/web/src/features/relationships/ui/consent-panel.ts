import { Component, DestroyRef, ElementRef, effect, inject, signal, ViewChild } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { BookingRealtime } from '../../bookings/infrastructure/booking-realtime';
import { RELATIONSHIP_PORT } from '../infrastructure/http-relationship-port';
import { RelationshipUseCases } from '../application/relationship-use-cases';
import type { InviteGrant,CustomerRequest,ProviderRequest } from '../domain/relationships';
import { canonicalMobile } from '../../provider/domain/provider-client-model';
import type { IScannerControls } from '@zxing/browser';
import { validInviteCode } from '../domain/membership-invite-model';

@Component({selector:'pertime-consent-panel',imports:[RouterLink],templateUrl:'./consent-panel.html',
 styleUrl:'./consent-panel.scss'})
export class ConsentPanel {
  private readonly route=inject(ActivatedRoute);
  private readonly destroy=inject(DestroyRef);
  @ViewChild('inviteVideo') video?:ElementRef<HTMLVideoElement>;
  private readonly port=inject(RELATIONSHIP_PORT);
  private readonly useCases=new RelationshipUseCases(this.port);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly businesses=signal<{id:string;name:string}[]>([]);
  readonly local=signal(false);
  readonly business=signal('');
  readonly customers=signal<CustomerRequest[]>([]);
  readonly providerRequests=signal<ProviderRequest[]>([]);
  readonly mobile=signal('');
  readonly ready=signal(false);
  readonly inviteGrant=signal<InviteGrant|null>(null);
  readonly inviteImage=signal('');
  readonly inviteSeconds=signal(0);
  readonly inviteToken=signal('');
  readonly scanningInvite=signal(false);
  private scanner?:IScannerControls;
  private generation=0;
  private destroyed=false;
  private inviteTimer?:ReturnType<typeof setInterval>;
  mobileValid(){return this.mobile().length<=64&&canonicalMobile(this.mobile().trim())!==null;}
  tokenValid(){return validInviteCode(this.inviteToken().trim());}

  readonly busy=signal(false);
  readonly error=signal('');
  readonly notice=signal('');
  readonly confirming=signal<{id:string;state:'granted'|'rejected'|'revoked'}|null>(null);
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeZone:'Asia/Tehran'});
  requestDate(value:string){const d=new Date(value);return Number.isNaN(d.getTime())?'—':this.date.format(d);}
  readonly states:Record<string,string>={pending:'در انتظار تأیید',granted:'تأیید شده',rejected:'رد شده',revoked:'رضایت لغو شد'};
  private readonly realtimePending=signal(false);
  constructor(){
    const unsubscribe=inject(BookingRealtime).subscribe(this.role,event=>{if(event==='membership.changed'||event==='sync')this.realtimePending.set(true);});
    this.destroy.onDestroy(()=>{this.destroyed=true;unsubscribe();this.stopInviteScan();this.clearInvite();});
    effect(()=>{if(this.realtimePending()&&this.ready()&&!this.busy())queueMicrotask(()=>void this.refreshRealtime());});
    void this.load();
  }
  private async refreshRealtime(){
    if(this.destroyed||this.busy()||!this.ready()||!this.realtimePending())return;
    this.realtimePending.set(false);this.busy.set(true);
    try{
      if(this.role==='customer'){const rows=await this.port.customerRequests(this.local());if(!this.destroyed)this.customers.set(rows);}
      else{const business=this.business();const rows=business?await this.port.providerRequests(this.local(),business):[];
        if(!this.destroyed&&this.business()===business)this.providerRequests.set(rows);}
    }catch{/* Explicit refresh remains available; keep QR/scanner and current list intact. */}
    finally{if(!this.destroyed)this.busy.set(false);}
  }
  async load(){
    if(this.busy())return;this.busy.set(true);this.error.set('');this.ready.set(false);this.stopInviteScan();this.clearInvite();
    try{
      this.local.set(await this.useCases.open(this.role));
      if(this.role==='customer')this.customers.set(await this.port.customerRequests(this.local()));
      else{const view=await this.useCases.select(this.local(),this.role,this.business()||this.route.snapshot.queryParamMap.get('businessId')||'');this.businesses.set(view.rows);this.business.set(view.selected);await this.refreshProvider();}
      this.ready.set(true);
    }catch{this.error.set('دریافت درخواست‌ها ناموفق بود.');}finally{this.busy.set(false);}
  }
  async select(value:string){if(this.busy())return;this.confirming.set(null);this.clearInvite();this.business.set(value);this.busy.set(true);this.error.set('');try{await this.refreshProvider();}catch{this.error.set('دریافت درخواست‌ها ناموفق بود.');}finally{this.busy.set(false);}}
  private async refreshProvider(){this.providerRequests.set(this.business()?await this.port.providerRequests(this.local(),this.business()):[]);}
  async request(){
    const mobile=canonicalMobile(this.mobile().trim());
    if(this.busy()||!this.ready()||!this.business()||!this.mobileValid()||!mobile)return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.port.requestRelationship(this.local(),this.business(),mobile);this.mobile.set('');await this.refreshProvider();this.notice.set('درخواست ارتباط ثبت شد. وضعیت و جهت درخواست در فهرست مشخص است. پیامک ارسال نشده است.');}
    catch{this.error.set('ثبت درخواست ناموفق بود. شماره را بررسی کنید؛ ارتباط ردشده یا لغوشده دوباره فعال نمی‌شود.');}finally{this.busy.set(false);}
  }
  async issueInvite(){
    if(this.busy()||!this.ready()||this.role!=='provider'||!this.business())return;
    this.clearInvite();this.error.set('');this.notice.set('');this.busy.set(true);
    try{
      const data=await this.useCases.issueInvitation(this.local(),this.business());
      const {default:QRCode}=await import('qrcode');
      const image=await QRCode.toDataURL(data.code,{width:280,margin:2,errorCorrectionLevel:'M'});
      if(this.destroyed)return;
      this.inviteGrant.set(data);this.inviteImage.set(image);
      const tick=()=>{const left=Math.max(0,Math.ceil((Date.parse(data.expiresUtc)-Date.now())/1000));this.inviteSeconds.set(left);if(left===0)this.clearInvite();};
      tick();if(this.inviteGrant())this.inviteTimer=setInterval(tick,250);
    }catch{if(!this.destroyed)this.error.set('ایجاد کد دعوت ناموفق بود. کسب‌وکار را بررسی کنید.');}
    finally{this.busy.set(false);}
  }
  private clearInvite(){clearInterval(this.inviteTimer);this.inviteTimer=undefined;this.inviteGrant.set(null);this.inviteImage.set('');this.inviteSeconds.set(0);}
  async scanInvite(){
    if(this.role!=='customer'||!this.ready()||this.busy()||this.scanningInvite()||!this.video)return;
    const generation=++this.generation;
    this.error.set('');this.notice.set('');this.scanningInvite.set(true);this.inviteToken.set('');
    try{
      const {RelationshipQrReader}=await import('../infrastructure/relationship-qr-reader');
      if(this.destroyed||generation!==this.generation)return;
      const controls=await new RelationshipQrReader().decodeFromVideoDevice(undefined,this.video.nativeElement,(result)=>{
        if(!result||generation!==this.generation)return;
        // Inbox refresh can temporarily hold busy; a scan only captures text.
        // Explicit submission still waits for the current mutation/request.
        const code=result.getText().trim();this.stopInviteScan();
        if(!validInviteCode(code)){this.error.set('این QR کد دعوت عضویت پرتایم نیست.');return;}
        // Scanning alone makes no API write; submit and consent are explicit.
        this.inviteToken.set(code);
      });
      if(this.destroyed||generation!==this.generation)controls.stop();
      else this.scanner=controls;
    }catch{
      if(!this.destroyed&&generation===this.generation){this.stopInviteScan();this.error.set('دوربین در دسترس نیست؛ کد دعوت را به‌صورت دستی وارد کنید.');}
    }
  }
  stopInviteScan(){
    this.generation++;this.scanner?.stop();this.scanner=undefined;this.scanningInvite.set(false);
    const media=this.video?.nativeElement.srcObject;
    if(media instanceof MediaStream)media.getTracks().forEach(track=>track.stop());
  }
  async redeemInvite(){
    const code=this.inviteToken().trim();
    if(this.role!=='customer'||!this.ready()||this.busy()||!validInviteCode(code))return;
    this.stopInviteScan();this.error.set('');this.notice.set('');this.busy.set(true);
    try{
      await this.useCases.redeemInvitation(this.local(),code);
      this.inviteToken.set('');
      this.notice.set('درخواست ارتباط ثبت شد. جهت و وضعیت درخواست را در فهرست زیر بررسی کنید.');
      this.customers.set(await this.port.customerRequests(this.local()));
    }catch{this.inviteToken.set('');this.error.set('کد دعوت نامعتبر، منقضی یا استفاده‌شده است؛ یا قبلاً درباره این عضویت تصمیم گرفته‌اید.');}
    finally{this.busy.set(false);}
  }
  async decide(){
    const value=this.confirming();if(!value||this.busy())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.useCases.decide(this.local(),this.role,value.id,value.state,this.business());if(this.role==='provider')await this.refreshProvider();else this.customers.set(await this.port.customerRequests(this.local()));this.confirming.set(null);this.notice.set('انتخاب شما ذخیره شد.');}
    catch{this.error.set('ذخیره رضایت ناموفق بود. وضعیت درخواست را بررسی کنید.');}finally{this.busy.set(false);}
  }
}
