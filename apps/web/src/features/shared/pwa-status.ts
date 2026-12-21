import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SwUpdate } from '@angular/service-worker';
import { firstValueFrom, fromEvent, interval, timeout } from 'rxjs';

interface InstallPromptEvent extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{outcome:'accepted'|'dismissed'}>;
}

@Component({
  selector:'pertime-pwa-status',
  template:`
    @if(!online()){<aside class="notice offline" role="status"><span>ارتباط با پرتایم برقرار نیست. مشاهده اطلاعات به‌روز یا ثبت تغییرات به اتصال نیاز دارد.</span><button type="button" (click)="checkReachability()">بررسی اتصال</button></aside>}
    @if(online()&&updateReady()){<aside class="notice" role="status"><span>نسخه جدید پرتایم آماده است. ابتدا تغییرات خود را ذخیره کنید.</span><button type="button" (click)="reload()">دریافت نسخه جدید</button></aside>}
    @if(online()&&offerInstall()&&!updateReady()){<aside class="notice install"><span>پرتایم را روی دستگاه خود نصب کنید.</span><button type="button" (click)="install()">نصب پرتایم</button><button type="button" (click)="dismiss()" aria-label="بستن پیشنهاد نصب">×</button></aside>}
  `,
  styles:[`
    .notice{direction:rtl;display:flex;align-items:center;justify-content:center;flex-wrap:wrap;gap:8px;padding:8px 14px;background:#1c263e;color:white;font-size:13px;text-align:center;line-height:1.55}
    button{min-height:44px;background:white;color:#1c263e;border:0;border-radius:8px;padding:6px 12px;font:inherit;cursor:pointer}
    .offline{background:#713c30}.install{background:#e7f7f7;color:#1c263e}
  `]
})
export class PwaStatus {
  readonly online=signal(navigator.onLine);
  readonly updateReady=signal(false);
  readonly offerInstall=signal(false);
  private prompt:InstallPromptEvent|null=null;
  private readonly updates=inject(SwUpdate);
  private readonly http=inject(HttpClient);
  private probeGeneration=0;
  constructor(){
    fromEvent(window,'online').pipe(takeUntilDestroyed()).subscribe(()=>{void this.checkReachability();});
    fromEvent(window,'offline').pipe(takeUntilDestroyed()).subscribe(()=>{this.probeGeneration++;this.online.set(false);});
    void this.checkReachability();
    interval(5000).pipe(takeUntilDestroyed()).subscribe(()=>{if(!this.online())void this.checkReachability();});
    fromEvent(window,'beforeinstallprompt').pipe(takeUntilDestroyed()).subscribe(event=>{
      event.preventDefault();this.prompt=event as InstallPromptEvent;this.offerInstall.set(true);
    });
    fromEvent(window,'appinstalled').pipe(takeUntilDestroyed()).subscribe(()=>this.dismiss());
    if(this.updates.isEnabled){
      this.updates.versionUpdates.pipe(takeUntilDestroyed()).subscribe(event=>{
        if(event.type==='VERSION_READY')this.updateReady.set(true);
      });
      this.updates.unrecoverable.pipe(takeUntilDestroyed()).subscribe(()=>this.updateReady.set(true));
    }
  }
  async checkReachability(){
    const generation=++this.probeGeneration;
    // Browser online state can be inaccurate after a cached service-worker navigation.
    // Probe the uncached status endpoint; never fetch or persist private account data.
    try{
      await firstValueFrom(this.http.get('/api/v1/status').pipe(timeout(4000)));
      if(generation===this.probeGeneration)this.online.set(true);
    }catch{if(generation===this.probeGeneration)this.online.set(false);}
  }
  async install(){
    const prompt=this.prompt;this.dismiss();
    if(!prompt)return;
    try{await prompt.prompt();await prompt.userChoice;}catch{/* Browser may decline unavailable installation. */}
  }
  dismiss(){this.prompt=null;this.offerInstall.set(false);}
  reload(){window.location.reload();}
}
