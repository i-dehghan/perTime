import { WorkspaceApi } from '../live/workspace-api';
import { Location } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

type Role = 'customer' | 'provider';
type Screen = 'splash' | 'login' | 'code';

const assets = '/figma/';
const codeLength = 4;
const resendDelaySeconds = 120;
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
  protected readonly visiblePhone = this.phone.value;

  constructor() {
    if (this.screen === 'login') void this.api.status().then(status => this.demoReady.set(status.workspace === true)).catch(() => this.demoReady.set(false));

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
      await this.router.navigate(['/', this.role, 'home']);
    } catch {
      this.demoError.set('ورود ناموفق بود. دوباره تلاش کنید.');
    } finally {
      this.demoBusy.set(false);
    }
  }

  protected get background(): string {
    if (this.role === 'provider') return assets + 'logo-mark.png';
    return assets + {
      splash: 'customer-splash-background.svg',
      login: 'customer-login-background.svg',
      code: 'customer-code-background.svg',
    }[this.screen];
  }

  protected goToCode(event: SubmitEvent): void {event.preventDefault();this.demoError.set('سرویس ارسال کد ورود هنوز فعال نیست.');}
  protected onCodeInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const value = normalizeDigits(input.value).replace(/[^0-9]/g, '').slice(0, codeLength);
    input.value = value;
    this.code.set(value);
    this.confirmation.set(null);
  }

  protected previewConfirmation(event: SubmitEvent): void {event.preventDefault();this.confirmation.set('unavailable');}
  protected resendPreviewCode(): void {this.confirmation.set('unavailable');}
  private readPhone(): string {
    const state = this.location.getState() as { phone?: unknown } | null;
    return typeof state?.phone === 'string' ? state.phone : '';
  }
}
