import { Component, inject, isDevMode, LOCALE_ID, signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { HttpClient, provideHttpClient } from '@angular/common/http';
import localeFa from '@angular/common/locales/fa';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideServiceWorker } from '@angular/service-worker';
import { provideRouter, RouterLink, RouterOutlet, Routes, withHashLocation } from '@angular/router';
import { timeout } from 'rxjs';
import colors from '../../../design/tokens/colors.json';

type ConnectionStatus = 'checking' | 'ready' | 'degraded' | 'unavailable';

@Component({
  selector: 'pertime-admin-preview',
  imports: [RouterLink],
  host: { '[style.--brand-text]': 'brandText' },
  template: `
    <main>
      <img src="icons/pertime-192.png" alt="" width="80" height="80">
      <h1>پنل مدیریت پرتایم</h1>
      <p role="status">{{ messages[status()] }}</p>
      <button type="button" (click)="checkConnection()" [disabled]="status() === 'checking'">
        بررسی دوباره
      </button>
      <nav class="preview-links" aria-label="پیش‌نمایش مسیرهای فرانت">
        <a routerLink="/customer">نمای مشتری</a>
        <a routerLink="/provider">نمای کسب‌وکار</a>
      </nav>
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

@Component({
  selector: 'pertime-admin',
  imports: [RouterOutlet],
  template: '<router-outlet />',
})
class AppShell {}

const routes: Routes = [
  { path: '', component: AdminShell, pathMatch: 'full', title: 'پنل مدیریت پرتایم' },
  ...(['customer', 'provider'] as const).flatMap((role) =>
    (['splash', 'login', 'code'] as const).map((screen) => ({
      path: screen === 'splash' ? role : `${role}/${screen}`,
      data: { role, screen },
      title: role === 'customer' ? 'پرتایم مشتری' : 'پرتایم کسب‌وکار',
      loadComponent: () => import('./features/access/access-preview').then((module) => module.AccessPreview),
    })),
  ),
  { path: '**', redirectTo: '' },
];

registerLocaleData(localeFa);
bootstrapApplication(AppShell, {
  providers: [
    provideHttpClient(),
    provideRouter(routes, withHashLocation()),
    { provide: LOCALE_ID, useValue: 'fa' },
    provideServiceWorker('ngsw-worker.js', { enabled: !isDevMode() }),
  ],
}).catch(console.error);
