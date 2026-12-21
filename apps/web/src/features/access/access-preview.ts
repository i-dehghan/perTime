import { IdentityApi, AccountRole } from './identity-api';
import { HttpErrorResponse } from '@angular/common/http';
import { WorkspaceApi } from '../live/workspace-api';
import { Location } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

type Role = AccountRole;
type Screen = 'splash' | 'login' | 'code';

const assets = '/figma/';
const codeLength = 6;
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
  private readonly api = inject(WorkspaceApi);
  private readonly identity = inject(IdentityApi);
  protected readonly demoReady = signal(false);
  protected readonly demoBusy = signal(false);
  protected readonly demoError = signal('');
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
  protected readonly registration = signal(false);
  protected readonly displayName = new FormControl('', {nonNullable: true, validators: [Validators.required, Validators.maxLength(120)]});
  protected toggleRegistration(): void {
    this.registration.update(value => !value);
    this.demoError.set('');
  }
  protected readonly visiblePhone = this.identity.pending?.role === this.role ? this.identity.pending.mobile : this.phone.value;

  constructor() {
    if (this.screen === 'login') void this.api.status().then(status => this.demoReady.set(status.workspace === true)).catch(() => this.demoReady.set(false));

    if (this.screen === 'code') {
      if (!this.identity.pending || this.identity.pending.role !== this.role) {
        void this.router.navigate(['/', this.role, 'login'], {replaceUrl: true});
      } else {
        this.startCountdown();
      }
    }
    this.destroyRef.onDestroy(() => clearInterval(this.resendTimer));
  }

  protected async demoLogin(): Promise<void> {
    if (!this.demoReady() || this.demoBusy()) return;
    this.demoBusy.set(true);
    this.demoError.set('');
    try {
      await this.api.post('/login/' + this.role, {});
      const session = await this.api.get<{role: string}>('/me');
      if (session.role !== this.role) throw new Error('Role mismatch');
      await this.router.navigate(this.role === 'admin' ? ['/admin'] : ['/', this.role, 'home']);
    } catch {
      this.demoError.set('ورود ناموفق بود. دوباره تلاش کنید.');
    } finally {
      this.demoBusy.set(false);
    }
  }

  protected get background(): string {
    if (this.role !== 'customer') return assets + 'logo-mark.png';
    return assets + {
      splash: 'customer-splash-background.svg',
      login: 'customer-login-background.svg',
      code: 'customer-code-background.svg',
    }[this.screen];
  }

  protected async goToCode(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (this.phone.invalid || this.demoBusy() || (this.registration() && !this.displayName.value.trim())) return;
    this.demoBusy.set(true); this.demoError.set('');
    try {
      await this.identity.request(normalizeDigits(this.phone.value), this.role, this.registration() ? this.displayName.value.trim() : undefined);
      await this.router.navigate(['/', this.role, 'code']);
    } catch (error) {
      this.demoError.set(this.errorMessage(error));
    } finally { this.demoBusy.set(false); }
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
    if (this.code().length !== codeLength || this.demoBusy()) return;
    this.demoBusy.set(true); this.demoError.set(''); this.confirmation.set(null);
    try {
      await this.identity.verify(this.code(), this.role);
      const me = await this.identity.me();
      if (me.role !== this.role) throw new Error('Role mismatch.');
      this.code.set('');
      await this.router.navigate(this.role === 'admin' ? ['/admin'] : ['/', this.role, 'home']);
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 401) this.confirmation.set('mismatch');
      else this.demoError.set(this.errorMessage(error));
    } finally { this.demoBusy.set(false); }
  }

  protected async resendPreviewCode(): Promise<void> {
    if (this.remainingSeconds() > 0 || this.demoBusy() || !this.identity.pending) return;
    this.demoBusy.set(true); this.demoError.set(''); this.confirmation.set(null);
    try {
      await this.identity.request(this.identity.pending.mobile, this.role, this.identity.pending.displayName);
      this.code.set(''); this.startCountdown();
    } catch (error) { this.demoError.set(this.errorMessage(error)); }
    finally { this.demoBusy.set(false); }
  }

  private startCountdown(): void {
    clearInterval(this.resendTimer);
    const tick = () => this.remainingSeconds.set(Math.max(0, Math.ceil(((this.identity.pending?.resendAt ?? 0) - Date.now()) / 1000)));
    tick(); this.resendTimer = setInterval(tick, 250);
  }

  private errorMessage(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 429) return 'تعداد تلاش‌ها بیش از حد مجاز است. کمی صبر کنید و دوباره تلاش کنید.';
      if (error.status === 503) return 'سرویس ارسال کد ورود هنوز فعال نیست.';
    }
    return 'ارتباط با سرویس ورود برقرار نشد. دوباره تلاش کنید.';
  }
  private readPhone(): string {
    const state = this.location.getState() as { phone?: unknown } | null;
    return typeof state?.phone === 'string' ? state.phone : '';
  }
}
