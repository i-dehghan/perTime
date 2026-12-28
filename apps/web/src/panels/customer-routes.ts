import { Routes } from '@angular/router';
import { accessRoutes, sharedRoutes } from './shared-routes';

export const customerRoutes: Routes = [
  { path: 'customer', redirectTo: '/customer/login', pathMatch: 'full' },
  ...accessRoutes('customer'),
  ...sharedRoutes('customer'),
  { path: 'customer/home', title: 'خانه پرتایم', loadComponent: () => import('../features/customer/ui/customer-home').then(m => m.CustomerHome) },
  { path: 'customer/businesses', data: { role: 'customer', screen: 'businesses' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/notifications', data: { role: 'customer' }, loadComponent: () => import('../features/notifications/ui/notifications-panel').then(m => m.NotificationsPanel) },
  { path: 'customer/profile', data: { role: 'customer', screen: 'profile' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/requests', redirectTo: 'customer/appointments', pathMatch: 'full' },
  { path: 'customer/business-profile', data: { role: 'customer' }, title: 'پروفایل کسب‌وکار پرتایم', loadComponent: () => import('../features/customer/ui/customer-public-profile').then(m=>m.CustomerPublicProfile) },
  { path: 'customer/details', data: { role: 'customer', screen: 'details' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/appointments', data: { role: 'customer', screen: 'appointments' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
  { path: 'customer/booking', data: { role: 'customer', screen: 'booking' }, loadComponent: () => import('../features/design-preview/design-preview').then(m => m.DesignPreview) },
];
