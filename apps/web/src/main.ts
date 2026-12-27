import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { timeout } from 'rxjs';
import colors from '../../../design/tokens/colors.json';
import { bootstrapPanel } from './panels/panel-bootstrap';
import { customerRoutes } from './panels/customer-routes';
import { providerRoutes } from './panels/provider-routes';
import { adminRoutes } from './panels/admin-routes';

type ConnectionStatus = 'checking' | 'ready' | 'degraded' | 'unavailable';

@Component({
  selector: 'pertime-portal',
  imports: [RouterLink],
  host: { '[style.--brand-text]': 'brandText' },
  template: `
    <main class="portal" dir="rtl">
      <section class="portal-hero"><img src="icons/pertime-192.png" alt="پرتایم" width="72" height="72"><div><p class="eyebrow">PerTime</p><h1>پرتایم</h1><p>مدیریت مراجعات دوره‌ای، زمان‌بندی و ارتباط با کسب‌وکارها</p></div></section>
      <section class="portal-panels" aria-label="انتخاب پنل">
        <a routerLink="/customer/login" class="portal-card"><span class="portal-symbol customer"></span><h2>پنل مشتریان</h2><p>مدیریت خدمات، موعدها و نوبت‌های من</p><strong>ورود به پنل</strong></a>
        <a routerLink="/provider/login" class="portal-card"><span class="portal-symbol provider"></span><h2>پنل کسب‌وکارها</h2><p>مدیریت مشتریان، خدمات و برنامه کاری</p><strong>ورود به پنل</strong></a>
        <a routerLink="/admin/login" class="portal-card admin"><span class="portal-symbol manager"></span><h2>پنل مدیریت</h2><p>مدیریت سامانه، گزارش عملکرد و تنظیمات</p><strong>ورود به پنل</strong></a>
      </section>
      <footer><span role="status">{{ messages[status()] }}</span><button type="button" (click)="checkConnection()" [disabled]="status() === 'checking'">بررسی اتصال</button></footer>
    </main>
  `,
})
class AdminShell {
  private readonly http = inject(HttpClient);

  protected readonly brandText = colors.navy;
  protected readonly status = signal<ConnectionStatus>('checking');
  protected readonly messages: Record<ConnectionStatus, string> = {
    checking: 'در حال بررسی اتصال…',
    ready: 'سرویس و پایگاه داده آماده‌اند.',
    degraded: 'سرویس در دسترس است. پایگاه داده آماده نیست.',
    unavailable: 'ارتباط با سرویس برقرار نشد.',
  };

  constructor() {
    this.checkConnection();
  }

  protected checkConnection(): void {
    this.status.set('checking');
    this.http.get<{ ready: boolean }>('/api/v1/status').pipe(timeout(8000)).subscribe({
      next: (result) => this.status.set(result.ready === true ? 'ready' : 'degraded'),
      error: () => this.status.set('unavailable'),
    });
  }
}

// Keep the original integrated development and acceptance portal.
bootstrapPanel([
  { path: '', component: AdminShell, pathMatch: 'full', title: 'پرتایم | انتخاب پنل' },
  ...customerRoutes,
  ...providerRoutes,
  ...adminRoutes,
  { path: '**', redirectTo: '' },
]);
