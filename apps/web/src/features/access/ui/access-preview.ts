import { IDENTITY_SESSION, AccountRole, AccessMode } from '../infrastructure/http-identity';
import { HttpErrorResponse } from '@angular/common/http';
import { Location } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

type Role = AccountRole;
type Screen = 'login' | 'code';

const assets = '/figma/';
const codeLength = 4;
const resendDelaySeconds = 60;
const minutesFormat = new Intl.NumberFormat('fa-IR');
const secondsFormat = new Intl.NumberFormat('fa-IR', { minimumIntegerDigits: 2 });

function normalizeDigits(value: string): string {
  return value.replace(/[۰-۹٠-٩]/g, (digit) => {
    const zero = digit >= '۰' ? '۰' : '٠';
    return String(digit.charCodeAt(0) - zero.charCodeAt(0));
  });
}

@Component({
  selector: 'pertime-access-preview',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './access-preview.html',
  styleUrl: './access-preview.scss',
})
export class AccessPreview {
  private readonly identity = inject(IDENTITY_SESSION);
  protected readonly mode = signal<AccessMode | null>(null);
  protected readonly modeLoading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly location = inject(Location);

  protected readonly role = this.route.snapshot.data['role'] as Role;
  protected readonly screen = this.route.snapshot.data['screen'] as Screen;
  protected readonly assets = assets;
  protected readonly path = ['/', this.role];

  private readonly destroyRef = inject(DestroyRef);
  private resendTimer: ReturnType<typeof setInterval> | undefined;
  protected readonly confirmation = signal<'matched' | 'mismatch' | 'unavailable' | null>(null);
  protected readonly code = signal('');
  protected readonly remainingSeconds = signal(resendDelaySeconds);
  protected readonly countdown = computed(() => {
    const remaining = this.remainingSeconds();
    return minutesFormat.format(Math.floor(remaining / 60)) + ':' + secondsFormat.format(remaining % 60);
  });
  protected readonly codeLength = codeLength;
  protected readonly enteredDigits = computed(() => this.code().padEnd(codeLength, ' ').split(''));
  protected readonly phone = new FormControl(this.readPhone(), {
    nonNullable: true,
    validators: [
      Validators.required,
      (control) => /^(?:0|\+98|0098)9(?![46])[0-9]{9}$/.test(
        normalizeDigits(control.value).replace(/[ -]/g, ''),
      ) ? null : { mobile: true },
    ],
  });
  protected readonly username = new FormControl('', {nonNullable: true, validators:[Validators.required, Validators.maxLength(128)]});
  protected readonly password = new FormControl('', {nonNullable: true, validators:[Validators.required, Validators.maxLength(256)]});
  protected readonly registration = signal(false);
  protected readonly displayName = new FormControl('', {nonNullable: true, validators: [Validators.required, Validators.maxLength(120)]});
  protected toggleRegistration(): void {
    this.registration.update(value => !value);
    this.error.set('');
  }
  protected readonly visiblePhone = this.identity.pending?.role === this.role ? this.identity.pending.mobile : this.phone.value;

  constructor() {
    if (this.screen === 'login') void this.loadMode();

    if (this.screen === 'code') {
      if (!this.identity.pending || this.identity.pending.role !== this.role) {
        void this.router.navigate(['/', this.role, 'login'], {replaceUrl: true});
      } else {
        this.code.set(this.identity.takeTestCode(this.role));
        this.startCountdown();
      }
    }
    this.destroyRef.onDestroy(() => { clearInterval(this.resendTimer); this.password.reset(); this.code.set(''); });
  }

  protected async loadMode(): Promise<void> {
    this.modeLoading.set(true); this.error.set('');
    try {
      const mode = await this.identity.accessMode();
      if (this.destroyRef.destroyed) return;
      this.mode.set(mode);
      if(mode.centralSso && this.route.snapshot.queryParamMap.get("sso")==="denied") this.error.set("حساب مرکزی به این پنل دسترسی ندارد.");
      if (mode.independentSessions) {
        try {
          const me = await this.identity.me(this.role);
          if (!this.destroyRef.destroyed && me.role === this.role) {
            await this.router.navigate(this.role === 'admin' ? ['/admin'] : ['/', this.role, 'home'], {replaceUrl:true});
          }
        } catch { /* No session for this panel: show its login form. */ }
      }
    } catch {
      this.error.set('ارتباط با سرویس ورود برقرار نشد. دوباره تلاش کنید.');
    } finally { this.modeLoading.set(false); }
  }

  protected centralSignIn(): void {
    if(this.mode()?.centralSso) window.location.assign("/api/v1/identity/sso/start/"+this.role);
  }

  protected async adminSignIn(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (this.role !== 'admin' || !this.mode()?.adminPasswordEnabled || this.username.invalid || this.password.invalid || this.busy()) return;
    this.busy.set(true); this.error.set('');
    const password = this.password.value;
    this.password.reset();
    let authenticated=false;
    try {
      await this.identity.signInAdmin(this.username.value.trim(), password);
      authenticated=true;
      const me = await this.identity.me(this.role);
      if (me.role !== 'admin') throw new Error('Role mismatch.');
      if (!await this.router.navigate(['/admin'], {replaceUrl:true})) throw new Error('Navigation failed.');
    } catch (error) {
      this.error.set(authenticated ? 'نشست ورود یا بارگذاری پنل تأیید نشد. دوباره تلاش کنید.' : error instanceof HttpErrorResponse && error.status === 401
        ? 'نام کاربری یا رمز عبور صحیح نیست.' : this.errorMessage(error));
    } finally { this.busy.set(false); }
  }

  protected get background(): string {
    if (this.role !== 'customer') return assets + 'logo-mark.png';
    return assets + {
      login: 'customer-login-background.svg',
      code: 'customer-code-background.svg',
    }[this.screen];
  }

  protected async goToCode(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (!this.mode() || this.phone.invalid || this.busy() || (this.registration() && !this.displayName.value.trim())) return;
    this.busy.set(true); this.error.set('');
    try {
      await this.identity.request(normalizeDigits(this.phone.value), this.role, this.registration() ? this.displayName.value.trim() : undefined, this.mode()?.testAuthentication === true);
      await this.router.navigate(['/', this.role, 'code']);
    } catch (error) {
      this.error.set(this.errorMessage(error));
    } finally { this.busy.set(false); }
  }
  protected onCodeInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const value = normalizeDigits(input.value).replace(/[^0-9]/g, '').slice(0, codeLength);
    input.value = value;
    this.code.set(value);
    this.confirmation.set(null);
  }

  protected async previewConfirmation(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (this.code().length !== codeLength || this.busy()) return;
    this.busy.set(true); this.error.set(''); this.confirmation.set(null);
    let authenticated=false;
    try {
      await this.identity.verify(this.code(), this.role);
      authenticated=true;
      const me = await this.identity.me(this.role);
      if (me.role !== this.role) throw new Error('Role mismatch.');
      this.code.set('');
      if (!await this.router.navigate(this.role === 'admin' ? ['/admin'] : ['/', this.role, 'home'], {replaceUrl:true})) throw new Error('Navigation failed.');
    } catch (error) {
      if (authenticated) { this.code.set(''); this.error.set('کد تأیید شد اما نشست یا بارگذاری پنل تأیید نشد. از طریق تغییر شماره موبایل دوباره وارد شوید.'); }
      else if (error instanceof HttpErrorResponse && error.status === 401) this.confirmation.set('mismatch');
      else this.error.set(this.errorMessage(error));
    } finally { this.busy.set(false); }
  }

  protected async resendPreviewCode(): Promise<void> {
    if (this.remainingSeconds() > 0 || this.busy() || !this.identity.pending) return;
    this.busy.set(true); this.error.set(''); this.confirmation.set(null);
    try {
      await this.identity.request(this.identity.pending.mobile, this.role, this.identity.pending.displayName, this.identity.pending.testAuthentication);
      this.code.set(this.identity.takeTestCode(this.role)); this.startCountdown();
    } catch (error) { this.error.set(this.errorMessage(error)); }
    finally { this.busy.set(false); }
  }

  private startCountdown(): void {
    clearInterval(this.resendTimer);
    const tick = () => this.remainingSeconds.set(Math.max(0, Math.ceil(((this.identity.pending?.resendAt ?? 0) - Date.now()) / 1000)));
    tick(); this.resendTimer = setInterval(tick, 250);
  }

  private errorMessage(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 429) return 'تعداد تلاش‌ها بیش از حد مجاز است. کمی صبر کنید و دوباره تلاش کنید.';
      if (error.status === 503) return 'ارسال کد ورود تأیید نشد. کمی صبر کنید و دوباره تلاش کنید.';
    }
    return 'ارتباط با سرویس ورود برقرار نشد. دوباره تلاش کنید.';
  }
  private readPhone(): string {
    const state = this.location.getState() as { phone?: unknown } | null;
    return typeof state?.phone === 'string' ? state.phone : '';
  }
}
