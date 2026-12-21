import { Component, inject, isDevMode, LOCALE_ID, signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { HttpClient, provideHttpClient } from '@angular/common/http';
import localeFa from '@angular/common/locales/fa';
import { bootstrapApplication } from '@angular/platform-browser';
import { PwaStatus } from './features/shared/pwa-status';
import { provideServiceWorker } from '@angular/service-worker';
import { provideRouter, RouterLink, RouterOutlet, Routes, withHashLocation } from '@angular/router';
import { timeout } from 'rxjs';
import colors from '../../../design/tokens/colors.json';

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

@Component({
  selector: 'pertime-admin',
  imports: [RouterOutlet, PwaStatus],
  template: '<pertime-pwa-status/><router-outlet />',
})
class AppShell {}

const routes: Routes = [
  { path: '', component: AdminShell, pathMatch: 'full', title: 'پرتایم | انتخاب پنل' },
  ...(['customer', 'provider'] as const).map(role => ({path: role, redirectTo: role + '/login', pathMatch: 'full' as const})),
  ...(['customer', 'provider'] as const).flatMap((role) =>
    (['login', 'code'] as const).map((screen) => ({
      path: `${role}/${screen}`,
      data: { role, screen },
      title: role === 'customer' ? 'پرتایم مشتری' : 'پرتایم کسب‌وکار',
      loadComponent: () => import('./features/access/access-preview').then((module) => module.AccessPreview),
    })),
  ),
  ...(['customer','provider'] as const).map(role => ({
    path: role + '/support', data: {role}, title: 'پشتیبانی پرتایم',
    loadComponent: () => import('./features/shared/support-panel').then(m => m.SupportPanel),
  })),
  ...(['customer','provider'] as const).map(role => ({
    path: role + '/relationships', data: {role}, title: 'ارتباط مشتری و کسب‌وکار',
    loadComponent: () => import('./features/shared/consent-panel').then(m => m.ConsentPanel),
  })),
  ...(['customer','provider'] as const).map(role => ({
    path: role + '/check-in', data: {role}, title: 'پذیرش پرتایم',
    loadComponent: () => import('./features/shared/check-in-panel').then(m => m.CheckInPanel),
  })),
  {
    path: 'customer/home',
    title: 'خانه پرتایم',
    loadComponent: () => import('./features/customer/customer-home').then((module) => module.CustomerHome),
  },
  // PerTime step 02: interactive previews and separate Figma reference gallery.
  { path: 'customer/businesses', data: { role: 'customer', screen: 'businesses' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/notifications', data: { role: 'customer' }, loadComponent: () => import('./features/shared/notifications-panel').then(m => m.NotificationsPanel) },
  { path: 'provider/notifications', data: { role: 'provider' }, loadComponent: () => import('./features/shared/notifications-panel').then(m => m.NotificationsPanel) },
  { path: 'customer/profile', data: { role: 'customer', screen: 'profile' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/requests', redirectTo: 'customer/appointments', pathMatch: 'full' },
  { path: 'provider/clients', data: { role: 'provider', screen: 'clients' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/visit', data: { role: 'provider', screen: 'visit' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/history', data: { role: 'provider', screen: 'history' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/requests', data: { role: 'provider', screen: 'requests' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/profile', data: { role: 'provider', screen: 'profile' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/schedule', data: { role: 'provider', screen: 'schedule' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/details', data: { role: 'customer', screen: 'details' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/appointments', data: { role: 'customer', screen: 'appointments' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/booking', data: { role: 'customer', screen: 'booking' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/payment-checkout/:intentId', loadComponent: () => import('./features/shared/payment-checkout').then(m => m.PaymentCheckout) },
  { path: 'provider/wallet', loadComponent: () => import('./features/shared/wallet-panel').then(m => m.WalletPanel) },
  { path: 'provider/subscriptions', loadComponent: () => import('./features/shared/subscription-panel').then(m => m.SubscriptionPanel) },
  { path: 'provider/home', data: { role: 'provider', screen: 'home' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/onboarding', data: { role: 'provider', screen: 'onboarding' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/setup', data: { role: 'provider', screen: 'setup' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/category', data: { role: 'provider', screen: 'category' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/services', data: { role: 'provider', screen: 'services' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/edit', data: { role: 'provider', screen: 'edit' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  ...(['login', 'code'] as const).map(screen => ({
    path: 'admin/' + screen, data: {role: 'admin', screen}, title: 'ورود مدیریت پرتایم',
    loadComponent: () => import('./features/access/access-preview').then(m => m.AccessPreview),
  })),
  { path: 'admin', data: { screen: 'dashboard' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/users', data: { screen: 'users' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/businesses', data: { screen: 'businesses' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/categories', data: { screen: 'categories' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/services', data: { screen: 'services' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/fields', data: { screen: 'fields' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/visits', data: { screen: 'visits' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/bookings', data: { screen: 'bookings' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/notifications', data: { screen: 'notifications' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/support', data: { screen: 'support' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/wallets', data: { screen: 'wallets' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/subscriptions', data: { screen: 'subscriptions' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/settings', data: { screen: 'settings' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: '**', redirectTo: '' },
];

registerLocaleData(localeFa);
bootstrapApplication(AppShell, {
  providers: [
    provideHttpClient(),
    provideRouter(routes, withHashLocation()),
    { provide: LOCALE_ID, useValue: 'fa' },
    provideServiceWorker('ngsw-worker.js', { enabled: !isDevMode(), registrationStrategy: 'registerWhenStable:5000' }),
  ],
}).catch(console.error);
