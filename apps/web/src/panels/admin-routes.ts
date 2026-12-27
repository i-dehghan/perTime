import { Routes } from '@angular/router';
import { accessRoutes } from './shared-routes';

export const adminRoutes: Routes = [
  ...accessRoutes('admin'),
  { path: 'admin', data: { screen: 'dashboard' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/users', data: { screen: 'users' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/businesses', data: { screen: 'businesses' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/categories', data: { screen: 'categories' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/services', data: { screen: 'services' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/fields', data: { screen: 'fields' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/visits', data: { screen: 'visits' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/bookings', data: { screen: 'bookings' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/notifications', data: { screen: 'notifications' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/support', data: { screen: 'support' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/financial-report', data: { screen: 'financial-report' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/wallets', data: { screen: 'wallets' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/subscriptions', data: { screen: 'subscriptions' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
  { path: 'admin/settings', data: { screen: 'settings' }, loadComponent: () => import('../features/admin/ui/admin-panel').then(m => m.AdminPanel) },
];
