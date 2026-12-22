import { Component, DestroyRef, ElementRef, inject, signal, ViewChild } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { OperationsApi, OperationBusiness } from '../live/operations-api';
import { WorkspaceApi, NamedRow } from '../live/workspace-api';
import { IdentityApi } from '../access/identity-api';
import { MobilePageHeader } from './mobile-page-header';
import type { IScannerControls } from '@zxing/browser';

interface Grant { code:string; expiresUtc:string }
interface Receipt { id:string; customerRelationshipId:string; displayName:string; redeemedUtc:string }

@Component({
  selector:'pertime-check-in-panel',
  imports:[RouterLink,MobilePageHeader],
  templateUrl:'./check-in-panel.html',
  styles:[`:host{display:block;color:#1c263e}main{max-width:480px;margin:auto;padding:20px;display:grid;gap:14px}section{display:grid;gap:12px;padding:16px;border:1px solid #d5e0e0;border-radius:16px}select,button,input{font:inherit;padding:10px;border:1px solid #9bb9b8;border-radius:12px;background:white;color:inherit}button:disabled{opacity:.5}.qr{max-width:280px;width:100%;margin:auto}video{width:100%;border-radius:16px}p{margin:0}p[role=alert]{color:#b43e30}.code{overflow-wrap:anywhere;direction:ltr;font-family:monospace;font-size:.75rem}
main{max-width:400px;box-sizing:border-box;padding:0 16px 30px}
pertime-mobile-page-header{margin-inline:-16px}
main>p{font-size:13px;color:#777;line-height:1.75}
main label{display:grid;gap:6px;min-width:0;font-size:13px}select,input{width:100%;min-width:0;box-sizing:border-box;min-height:44px;border-radius:16px;border-color:#ddd}
button{min-height:44px;border-radius:16px}
.scan-surface{position:relative;min-height:320px;display:grid;place-items:center;gap:12px;padding:22px;background:#080808;border-radius:16px;color:#fff;isolation:isolate;overflow:hidden}
.scan-surface video{grid-area:1/1;inline-size:100%;object-fit:cover}
.scan-surface .scan-corners{grid-area:1/1;inline-size:min(100%,250px);aspect-ratio:1;border:2px solid #ff6b5a;border-radius:7px;box-shadow:0 0 0 200px #0003;pointer-events:none}
.scan-surface button{z-index:1;width:100%;border:0;background:#0caeb0;color:#fff}
.scan-surface p{z-index:1;text-align:center;font-size:12px;color:#eee;margin:0}
.qr-card button{background:#0caeb0;color:white;border:0}
`]
})
export class CheckInPanel {
  private readonly route=inject(ActivatedRoute);
  private readonly api=inject(OperationsApi);
  private readonly workspace=inject(WorkspaceApi);
  private local=false;
  private readonly identity=inject(IdentityApi);
  private readonly destroy=inject(DestroyRef);
  @ViewChild('video') video?:ElementRef<HTMLVideoElement>;
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly businesses=signal<{id:string;name:string}[]>([]);
  readonly business=signal('');
  readonly busy=signal(false);
  readonly error=signal('');
  readonly qr=signal('');
  readonly grant=signal<Grant|null>(null);
  readonly seconds=signal(0);
  readonly token=signal('');
  readonly receipt=signal<Receipt|null>(null);
  readonly scanning=signal(false);
  private scanner?:IScannerControls;
  private generation=0;
  private destroyed=false;
  private timer?:ReturnType<typeof setInterval>;

  constructor(){
    this.destroy.onDestroy(()=>{this.destroyed=true;this.stopScan();clearInterval(this.timer);this.clearCode();});
    void this.load();
  }

  async load(){
    if(this.busy())return;
    this.busy.set(true);this.error.set('');
    try{
      const status=await this.workspace.status();this.local=status.localAcceptance===true;
      if((await this.identity.me(this.role)).role!==this.role)throw new Error('Invalid role');
      const rows=this.local
        ? (this.role==='customer'
          ? (await this.workspace.get<{businesses:NamedRow[]}>('/customer/businesses')).businesses
          : await this.workspace.get<NamedRow[]>('/businesses')).map(b=>({id:String(b.id),name:b.name}))
        : await this.api.list<OperationBusiness>('/'+this.role+'/businesses');
      if(this.destroyed)return;
      this.businesses.set(rows);
      const requested=this.business()||this.route.snapshot.queryParamMap.get('businessId')||'';
      const selected=rows.some(b=>b.id===requested)?requested:rows.length===1?rows[0].id:'';
      if(selected!==this.business())this.select(selected);
    }catch{this.error.set('ورود به حساب یا دریافت کسب‌وکارها ناموفق بود.');}
    finally{this.busy.set(false);}
  }
  private post<T>(path:string,body:object):Promise<T>{return this.local?this.workspace.post(path,body) as Promise<T>:this.api.post<T>(path,body);}
  select(id:string){this.stopScan();this.clearCode();this.receipt.set(null);this.token.set('');this.business.set(id);this.error.set('');}
  async issue(){
    if(!this.business()||this.busy())return;
    this.clearCode();this.error.set('');this.busy.set(true);
    try{
      const data=await this.post<Grant>('/customer/businesses/'+encodeURIComponent(this.business())+'/check-in/issue',{});
      const {default:QRCode}=await import('qrcode');
      const qr=await QRCode.toDataURL(data.code,{width:280,margin:2,errorCorrectionLevel:'M'});
      if(this.destroyed)return;
      this.grant.set(data);this.qr.set(qr);
      const tick=()=>{const left=Math.max(0,Math.ceil((Date.parse(data.expiresUtc)-Date.now())/1000));this.seconds.set(left);if(left===0)this.clearCode();};
      tick();if(this.grant())this.timer=setInterval(tick,250);
    }catch{this.error.set('ایجاد کد پذیرش ناموفق بود. ارتباط مجاز با کسب‌وکار را بررسی کنید.');}
    finally{this.busy.set(false);}
  }
  private clearCode(){clearInterval(this.timer);this.timer=undefined;this.grant.set(null);this.qr.set('');this.seconds.set(0);}
  async scan(){
    if(!this.business()||this.busy()||this.scanning()||!this.video)return;
    const generation=++this.generation;
    this.error.set('');this.scanning.set(true);this.receipt.set(null);
    try{
      const {BrowserQRCodeReader}=await import('@zxing/browser');
      if(this.destroyed||generation!==this.generation)return;
      const reader=new BrowserQRCodeReader();
      const controls=await reader.decodeFromVideoDevice(undefined,this.video.nativeElement,(result)=>{
        if(!result||generation!==this.generation||this.busy())return;
        this.token.set(result.getText());this.stopScan();void this.redeem();
      });
      if(this.destroyed||generation!==this.generation)controls.stop();
      else this.scanner=controls;
    }catch{
      if(!this.destroyed&&generation===this.generation){this.stopScan();this.error.set('دوربین در دسترس نیست؛ کد را به‌صورت دستی وارد کنید.');}
    }
  }
  stopScan(){this.generation++;this.scanner?.stop();this.scanner=undefined;this.scanning.set(false);
    const media=this.video?.nativeElement.srcObject;
    if(media instanceof MediaStream)media.getTracks().forEach(track=>track.stop());
  }
  async redeem(){
    const code=this.token().trim();if(!this.business()||!code||this.busy())return;
    this.stopScan();this.error.set('');this.receipt.set(null);this.busy.set(true);
    try{
      this.receipt.set(await this.post<Receipt>('/provider/businesses/'+encodeURIComponent(this.business())+'/check-in/redeem',{code}));
      this.token.set('');
    }catch{this.token.set('');this.error.set('کد نامعتبر، منقضی یا استفاده‌شده است، یا متعلق به این کسب‌وکار نیست.');}
    finally{this.busy.set(false);}
  }
}
