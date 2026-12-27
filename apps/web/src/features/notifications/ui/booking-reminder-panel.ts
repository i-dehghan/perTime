import { Component,computed,inject,input,signal } from '@angular/core';
import { FormControl,ReactiveFormsModule } from '@angular/forms';
import { SwPush } from '@angular/service-worker';
import { OperationsApi } from '../../live/operations-api';
import { WorkspaceApi } from '../../live/workspace-api';
import { PreviewDialog } from '../../shared/preview-dialog';
import { ScrollNumberPicker } from '../../shared/scroll-number-picker';

interface ReminderPreference {enabled:boolean;amount:number;unit:'hours'|'days';smsEnabled:boolean;pushEnabled:boolean}
interface PushConfiguration {enabled:boolean;publicKey:string|null}

@Component({
  selector:'pertime-booking-reminder',
  imports:[PreviewDialog,ScrollNumberPicker,ReactiveFormsModule],
  template:`
    <button class="reminder-trigger" type="button" data-pt-action="neutral" (click)="open()" [disabled]="busy()" aria-haspopup="dialog">تنظیم یادآوری نوبت</button>
    @if (opened()) {
      <pertime-preview-dialog heading="یادآوری نوبت" [sheet]="true" (dismissed)="close()">
        <section class="appointment-reminder" aria-label="تنظیمات یادآوری">
          @if (loading()) {<p role="status">در حال دریافت تنظیمات…</p>}
          @else if (loaded()) {
            <p>زمان یادآوری برای همین نوبت است و پس از تأیید آن اجرا می‌شود.</p>
            <label class="choice"><input type="checkbox" [checked]="enabled()" [disabled]="busy()" (change)="enabled.set($any($event.target).checked)"> یادآوری در اعلان‌های پرتایم</label>
            @if (enabled()) {
              <div class="units" aria-label="واحد زمان یادآوری">
                <button type="button" [attr.aria-pressed]="unit()==='hours'" [disabled]="busy()" (click)="setUnit('hours')">ساعت قبل</button>
                <button type="button" [attr.aria-pressed]="unit()==='days'" [disabled]="busy()" (click)="setUnit('days')">روز قبل</button>
              </div>
              <pertime-scroll-number-picker label="زمان یادآوری" [control]="amount" [min]="1" [max]="unit()==='days'?30:720" [unit]="unit()==='days'?'روز قبل':'ساعت قبل'" [disabled]="busy()"/>
              <label class="choice"><input type="checkbox" [checked]="smsEnabled()" [disabled]="busy()" (change)="smsEnabled.set($any($event.target).checked)"> پیامک به شماره تأییدشده من</label>
              <label class="choice"><input type="checkbox" [checked]="pushEnabled()" [disabled]="busy()" (change)="pushEnabled.set($any($event.target).checked)"> اعلان روی گوشی (Push)</label>
              <p class="hint">پیامک به فعال بودن سرویس، اعتبار کسب‌وکار و رضایت شما وابسته است. اعلان گوشی به اجازه مرورگر و ثبت دستگاه نیاز دارد.</p>
              @if (local()) {<p class="hint">در محیط محلی، فقط اعلان داخلی ایجاد می‌شود؛ پیامک و اعلان گوشی ارسال نمی‌شود.</p>}
              @else if (pushEnabled()) {
                @if (pushConfiguration()?.enabled && swSupported()) {
                  <div class="device-actions">
                    <button type="button" data-pt-action="neutral" [disabled]="busy()" (click)="registerDevice()">فعال کردن اعلان این دستگاه</button>
                    <button type="button" data-pt-action="neutral" [disabled]="busy()" (click)="removeDevice()">قطع اعلان این دستگاه</button>
                  </div>
                } @else {<p class="hint">اعلان گوشی در این محیط هنوز فعال نشده یا نصب و اجازه برنامه لازم است.</p>}
              }
            }
            <div class="actions">
              <button type="button" data-pt-action="primary" [disabled]="busy()" (click)="save()">ذخیره یادآوری</button>
              <button type="button" data-pt-action="neutral" [disabled]="busy()" (click)="close()">انصراف</button>
            </div>
          }
          @if(error()) {<p role="alert">{{error()}}</p>}
          @if(deviceNotice()) {<p role="status">{{deviceNotice()}}</p>}
        </section>
      </pertime-preview-dialog>
    }
    @if(saved()) {<p class="saved" role="status">{{saved()}}</p>}
  `,
  styles:[`:host{display:block;min-width:0}.reminder-trigger{width:100%;margin-top:5px}.appointment-reminder{display:grid;gap:14px;color:#1c263e}.appointment-reminder p{margin:0;font-size:13px;line-height:1.75}.appointment-reminder .choice{display:flex;align-items:center;gap:8px;min-height:44px;font-size:14px}.choice input{width:20px;height:20px;min-height:0;accent-color:#087e80;flex:none}.units,.actions,.device-actions{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px}.units button{font:inherit;border:1px solid #d5e0e0;border-radius:12px;background:#fff;color:#1c263e;min-height:44px}.units button[aria-pressed=true]{background:#e5f5f4;border-color:#087e80;font-weight:650}.hint{background:#f0f8f7;border-radius:12px;padding:8px;color:#52636d}.saved{margin:3px;color:#087e80;font-size:13px}.appointment-reminder p[role=alert]{color:#a52b2b}`]
})
export class BookingReminderPanel {
  readonly bookingId=input.required<number|string>();
  readonly businessId=input.required<number|string>();
  readonly local=input.required<boolean>();
  private readonly workspace=inject(WorkspaceApi);private readonly operations=inject(OperationsApi);private readonly swPush=inject(SwPush);
  readonly opened=signal(false);readonly loading=signal(false);readonly loaded=signal(false);readonly busy=signal(false);
  readonly enabled=signal(false);readonly smsEnabled=signal(false);readonly pushEnabled=signal(false);readonly unit=signal<'hours'|'days'>('days');
  readonly amount=new FormControl(3,{nonNullable:true});readonly error=signal('');readonly saved=signal('');readonly deviceNotice=signal('');
  readonly pushConfiguration=signal<PushConfiguration|null>(null);
  readonly swSupported=computed(()=>this.swPush.isEnabled&&typeof Notification!=='undefined'&&typeof PushManager!=='undefined');
  private path(){return this.local()?'/customer/bookings/'+encodeURIComponent(String(this.bookingId()))+'/reminder':'/customer/businesses/'+encodeURIComponent(String(this.businessId()))+'/bookings/'+encodeURIComponent(String(this.bookingId()))+'/reminder';}
  async open(){
    this.opened.set(true);this.error.set('');this.saved.set('');this.deviceNotice.set('');this.loading.set(true);this.loaded.set(false);this.pushConfiguration.set(null);
    const path=this.path();
    try{
      const data=await (this.local()?this.workspace:this.operations).get<ReminderPreference>(path);
      if(!this.opened())return;
      this.enabled.set(data.enabled);this.amount.setValue(data.amount);this.unit.set(data.unit);
      this.smsEnabled.set(data.smsEnabled);this.pushEnabled.set(data.pushEnabled);this.loaded.set(true);
      if(!this.local())try{this.pushConfiguration.set(await this.operations.get<PushConfiguration>('/customer/push/configuration'));}catch{/* preference remains usable */}
    }catch{this.error.set('دریافت تنظیمات یادآوری ناموفق بود.');}
    finally{this.loading.set(false);}
  }
  close(){if(!this.busy()&&!this.loading())this.opened.set(false);}
  setUnit(value:'hours'|'days'){this.unit.set(value);if(value==='days'&&this.amount.value>30)this.amount.setValue(30);}
  async save(){
    if(!this.loaded()||this.busy())return;
    const enabled=this.enabled(),amount=this.amount.value,unit=this.unit();
    if(!Number.isInteger(amount)||amount<1||amount>(unit==='days'?30:720)){this.error.set('زمان یادآوری معتبر نیست.');return;}
    this.busy.set(true);this.error.set('');
    const body:ReminderPreference={enabled,amount,unit,smsEnabled:enabled&&this.smsEnabled(),pushEnabled:enabled&&this.pushEnabled()};
    try{
      await (this.local()?this.workspace:this.operations).post(this.path(),body);
      this.opened.set(false);this.saved.set(enabled?'تنظیم یادآوری ذخیره شد؛ ارسال پس از تأیید نوبت و با رعایت مجوز هر کانال انجام می‌شود.':'یادآوری این نوبت متوقف شد.');
    }catch{this.error.set('ذخیره یادآوری ناموفق بود؛ ممکن است وضعیت نوبت تغییر کرده باشد.');}
    finally{this.busy.set(false);}
  }
  async registerDevice(){
    const key=this.pushConfiguration()?.publicKey;if(!key||!this.swSupported()||this.busy())return;
    this.busy.set(true);this.error.set('');this.deviceNotice.set('');
    try{
      // The subscription request happens directly on the user gesture, never on page load.
      const sub=await this.swPush.requestSubscription({serverPublicKey:key});
      const json=sub.toJSON();
      if(!json.endpoint||!json.keys?.['p256dh']||!json.keys?.['auth'])throw new Error('Invalid subscription.');
      await this.operations.post('/customer/push/subscribe',{endpoint:json.endpoint,publicKey:json.keys['p256dh'],authSecret:json.keys['auth']});
      this.deviceNotice.set('این دستگاه برای اعلان گوشی ثبت شد. تنظیم یادآوری را هم ذخیره کنید.');
    }catch{this.error.set('ثبت دستگاه ناموفق بود. اجازه اعلان، نصب برنامه یا ثبت قبلی دستگاه را بررسی کنید.');}
    finally{this.busy.set(false);}
  }
  async removeDevice(){
    if(!this.swSupported()||this.busy())return;
    this.busy.set(true);this.error.set('');this.deviceNotice.set('');
    try{
      const registration=await navigator.serviceWorker.getRegistration();
      const sub=await registration?.pushManager.getSubscription();
      if(sub){await this.operations.post('/customer/push/unsubscribe',{endpoint:sub.endpoint});await this.swPush.unsubscribe();}
      this.deviceNotice.set('ثبت اعلان این دستگاه قطع شد.');
    }catch{this.error.set('قطع ثبت دستگاه ناموفق بود.');}
    finally{this.busy.set(false);}
  }
}
