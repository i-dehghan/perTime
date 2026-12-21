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
        <a routerLink="/live-demo">نسخه متصل به سرور</a>
        <a routerLink="/customer">نمای مشتری</a>
        <a routerLink="/provider">نمای کسب‌وکار</a>
        <a routerLink="/admin">پنل مدیریت</a>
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
  { path: 'live-demo', loadComponent: () => import('./features/live/live-demo').then(m => m.LiveDemo) },
  { path: '', component: AdminShell, pathMatch: 'full', title: 'پنل مدیریت پرتایم' },
  ...(['customer', 'provider'] as const).flatMap((role) =>
    (['splash', 'login', 'code'] as const).map((screen) => ({
      path: screen === 'splash' ? role : `${role}/${screen}`,
      data: { role, screen },
      title: role === 'customer' ? 'پرتایم مشتری' : 'پرتایم کسب‌وکار',
      loadComponent: () => import('./features/access/access-preview').then((module) => module.AccessPreview),
    })),
  ),
  {
    path: 'customer/home',
    title: 'خانه پرتایم',
    loadComponent: () => import('./features/customer/customer-home').then((module) => module.CustomerHome),
  },
  // PerTime step 02: interactive previews and separate Figma reference gallery.
  { path: 'figma-reference', title: 'مرجع طراحی پرتایم', loadComponent: () => import('./features/design-preview/design-preview').then(m => m.FrameGallery) },
  { path: 'customer/businesses', data: { role: 'customer', screen: 'businesses' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/notifications', data: { role: 'customer' }, loadComponent: () => import('./features/shared/demo-notifications').then(m => m.DemoNotifications) },
  { path: 'provider/notifications', data: { role: 'provider' }, loadComponent: () => import('./features/shared/demo-notifications').then(m => m.DemoNotifications) },
  { path: 'customer/messages', data: { role: 'customer', screen: 'messages' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/contacts', data: { role: 'customer', screen: 'contacts' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/chat', data: { role: 'customer', screen: 'chat' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/profile', data: { role: 'customer', screen: 'profile' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/edit', data: { role: 'customer', screen: 'edit' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/requests', data: { role: 'customer', screen: 'requests' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/saved', data: { role: 'customer', screen: 'saved' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/clients', data: { role: 'provider', screen: 'clients' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/visit', data: { role: 'provider', screen: 'visit' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/history', data: { role: 'provider', screen: 'history' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/messages', data: { role: 'provider', screen: 'messages' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/requests', data: { role: 'provider', screen: 'requests' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/profile', data: { role: 'provider', screen: 'profile' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/schedule', data: { role: 'provider', screen: 'schedule' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/details', data: { role: 'customer', screen: 'details' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/appointments', data: { role: 'customer', screen: 'appointments' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/reviews', data: { role: 'customer', screen: 'reviews' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/booking', data: { role: 'customer', screen: 'booking' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/scanner', data: { role: 'customer', screen: 'scanner' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/home', data: { role: 'provider', screen: 'home' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/onboarding', data: { role: 'provider', screen: 'onboarding' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/setup', data: { role: 'provider', screen: 'setup' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/category', data: { role: 'provider', screen: 'category' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/services', data: { role: 'provider', screen: 'services' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/edit', data: { role: 'provider', screen: 'edit' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/wallet', data: { role: 'provider', screen: 'wallet' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/recharge', data: { role: 'provider', screen: 'recharge' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/contacts', data: { role: 'provider', screen: 'contacts' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/chat', data: { role: 'provider', screen: 'chat' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/scanner', data: { role: 'provider', screen: 'scanner' }, loadComponent: () => import('./features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'admin', data: { screen: 'dashboard' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/users', data: { screen: 'users' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/businesses', data: { screen: 'businesses' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/categories', data: { screen: 'categories' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/services', data: { screen: 'services' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/fields', data: { screen: 'fields' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/visits', data: { screen: 'visits' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/bookings', data: { screen: 'bookings' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/notifications', data: { screen: 'notifications' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/settings', data: { screen: 'settings' }, loadComponent: () => import('./features/admin/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin-preview', data: { screen: 'dashboard' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/users', data: { screen: 'users' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/businesses', data: { screen: 'businesses' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/categories', data: { screen: 'categories' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/services', data: { screen: 'services' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/fields', data: { screen: 'fields' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/reminders', data: { screen: 'reminders' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/sms', data: { screen: 'sms' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/reviews', data: { screen: 'reviews' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
  { path: 'admin-preview/tickets', data: { screen: 'tickets' }, loadComponent: () => import('./features/admin/admin-preview').then(m => m.AdminPreview) },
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
