import { Routes } from '@angular/router';
import { accessRoutes, sharedRoutes } from './shared-routes';

export const providerRoutes: Routes = [
  { path: 'provider', redirectTo: '/provider/onboarding', pathMatch: 'full' },
  ...accessRoutes('provider'),
  ...sharedRoutes('provider'),
  { path: 'provider/notifications', data: { role: 'provider' }, loadComponent: () => import('../features/notifications/ui/notifications-panel').then(m => m.NotificationsPanel) },
  { path: 'provider/clients', data: { role: 'provider', screen: 'clients' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/visit', data: { role: 'provider', screen: 'visit' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/history', data: { role: 'provider', screen: 'history' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/requests', data: { role: 'provider', screen: 'requests' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/profile', data: { role: 'provider', screen: 'profile' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/schedule', data: { role: 'provider', screen: 'schedule' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/payment-checkout/:intentId', loadComponent: () => import('../features/commerce/ui/payment-checkout').then(m => m.PaymentCheckout) },
  { path: 'provider/wallet', loadComponent: () => import('../features/commerce/ui/wallet-panel').then(m => m.WalletPanel) },
  { path: 'provider/subscriptions', loadComponent: () => import('../features/commerce/ui/subscription-panel').then(m => m.SubscriptionPanel) },
  { path: 'provider/home', data: { role: 'provider', screen: 'home' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/onboarding', data: { role: 'provider', screen: 'onboarding' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/setup', data: { role: 'provider', screen: 'setup' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/category', data: { role: 'provider', screen: 'category' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/services', data: { role: 'provider', screen: 'services' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'provider/edit', data: { role: 'provider', screen: 'edit' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
];
