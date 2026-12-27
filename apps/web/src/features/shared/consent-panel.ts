import { Component, DestroyRef, ElementRef, inject, signal, ViewChild } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IdentityApi } from '../access/identity-api';
import { OperationsApi, OperationBusiness } from '../live/operations-api';
import { WorkspaceApi, NamedRow } from '../live/workspace-api';
import { canonicalMobile } from '../provider/domain/provider-client-model';
import type { IScannerControls } from '@zxing/browser';
import { validInviteCode } from '../relationships/domain/membership-invite-model';

interface InviteGrant {code:string;expiresUtc:string}

interface CustomerRequest {relationshipId:string;businessId:string;businessName:string;state:string;requestedUtc:string}
interface ProviderRequest {id:string;state:string;mobileHint:string;requestedUtc:string}

@Component({selector:'pertime-consent-panel',imports:[RouterLink],templateUrl:'./consent-panel.html',
 styleUrl:'./consent-panel.scss'})
export class ConsentPanel {
  private readonly route=inject(ActivatedRoute);
  private readonly destroy=inject(DestroyRef);
  @ViewChild('inviteVideo') video?:ElementRef<HTMLVideoElement>;
  private readonly identity=inject(IdentityApi);
  private readonly api=inject(OperationsApi);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly businesses=signal<{id:string;name:string}[]>([]);
  private readonly workspace=inject(WorkspaceApi); readonly local=signal(false);
  private get<T>(path:string):Promise<T>{return this.local()?this.workspace.get<T>(path):this.api.get<T>(path);}
  private post(path:string,body:object):Promise<unknown>{return this.local()?this.workspace.post(path,body):this.api.post(path,body);}
  private providerPath(){return (this.local()?'/businesses/':'/provider/businesses/')+encodeURIComponent(this.business())+'/relationships';}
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
  constructor(){this.destroy.onDestroy(()=>{this.destroyed=true;this.stopInviteScan();this.clearInvite();});void this.load();}
  async load(){
    if(this.busy())return;this.busy.set(true);this.error.set('');this.ready.set(false);this.stopInviteScan();this.clearInvite();
    try{
      const status=await this.workspace.status();this.local.set(status.localAcceptance===true);
      if((await this.identity.me(this.role)).role!==this.role)throw new Error('Role mismatch');
      if(this.role==='customer')this.customers.set(await this.get<CustomerRequest[]>('/customer/relationships'));
      else{const businesses=this.local()?(await this.workspace.get<NamedRow[]>('/businesses')).map(b=>({id:String(b.id),name:b.name})):await this.api.list<OperationBusiness>('/provider/businesses');this.businesses.set(businesses);const requested=this.business()||this.route.snapshot.queryParamMap.get('businessId')||'';this.business.set(businesses.some(b=>b.id===requested)?requested:businesses.length===1?businesses[0].id:'');await this.refreshProvider();}
      this.ready.set(true);
    }catch{this.error.set('دریافت درخواست‌ها ناموفق بود.');}finally{this.busy.set(false);}
  }
  async select(value:string){if(this.busy())return;this.clearInvite();this.business.set(value);this.busy.set(true);this.error.set('');try{await this.refreshProvider();}catch{this.error.set('دریافت درخواست‌ها ناموفق بود.');}finally{this.busy.set(false);}}
  private async refreshProvider(){this.providerRequests.set(this.business()?await this.get<ProviderRequest[]>(this.providerPath()):[]);}
  async request(){
    const mobile=canonicalMobile(this.mobile().trim());
    if(this.busy()||!this.ready()||!this.business()||!this.mobileValid()||!mobile)return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.post(this.providerPath(),{mobile});this.mobile.set('');await this.refreshProvider();this.notice.set('درخواست برای تأیید مشتری ثبت شد. پیامک ارسال نشده است.');}
    catch{this.error.set('ثبت درخواست ناموفق بود. شماره را بررسی کنید؛ ارتباط ردشده یا لغوشده دوباره فعال نمی‌شود.');}finally{this.busy.set(false);}
  }
  async issueInvite(){
    if(this.busy()||!this.ready()||this.role!=='provider'||!this.business())return;
    this.clearInvite();this.error.set('');this.notice.set('');this.busy.set(true);
    try{
      const data=await this.post(this.providerPath()+'/qr/issue',{}) as InviteGrant;
      if(!validInviteCode(data.code)||!Number.isFinite(Date.parse(data.expiresUtc)))throw new Error('Invalid invitation');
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
      const {BrowserQRCodeReader}=await import('@zxing/browser');
      if(this.destroyed||generation!==this.generation)return;
      const controls=await new BrowserQRCodeReader().decodeFromVideoDevice(undefined,this.video.nativeElement,(result)=>{
        if(!result||generation!==this.generation||this.busy())return;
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
      await this.post('/customer/relationships/qr/redeem',{code});
      this.inviteToken.set('');
      this.notice.set('درخواست ارتباط ثبت شد. برای عضویت، درخواست کسب‌وکار را در فهرست زیر بررسی و تأیید کنید.');
      this.customers.set(await this.get<CustomerRequest[]>('/customer/relationships'));
    }catch{this.inviteToken.set('');this.error.set('کد دعوت نامعتبر، منقضی یا استفاده‌شده است؛ یا قبلاً درباره این عضویت تصمیم گرفته‌اید.');}
    finally{this.busy.set(false);}
  }
  async decide(){
    const value=this.confirming();if(!value||this.busy())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.post('/customer/relationships/'+encodeURIComponent(value.id)+'/decision',{state:value.state});this.customers.set(await this.get<CustomerRequest[]>('/customer/relationships'));this.confirming.set(null);this.notice.set('انتخاب شما ذخیره شد.');}
    catch{this.error.set('ذخیره رضایت ناموفق بود. وضعیت درخواست را بررسی کنید.');}finally{this.busy.set(false);}
  }
}
