import { Routes } from '@angular/router';

// Each independently built public panel registers only its own reachable routes.
export function accessRoutes(role: 'customer' | 'provider' | 'admin'): Routes {
  return (['login', 'code'] as const).map(screen => ({
    path: role + '/' + screen, data: { role, screen },
    title: role === 'admin' ? 'ورود مدیریت پرتایم' : role === 'customer' ? 'پرتایم مشتری' : 'پرتایم کسب‌وکار',
    loadComponent: () => import('../features/access/ui/access-preview').then(m => m.AccessPreview),
  }));
}

export function sharedRoutes(role: 'customer' | 'provider'): Routes {
  return [
    { path: role + '/support', data: { role }, title: 'پشتیبانی پرتایم', loadComponent: () => import('../features/support/ui/support-panel').then(m => m.SupportPanel) },
    { path: role + '/relationships', data: { role }, title: 'ارتباط مشتری و کسب‌وکار', loadComponent: () => import('../features/relationships/ui/consent-panel').then(m => m.ConsentPanel) },
    { path: role + '/check-in', data: { role }, title: 'پذیرش پرتایم', loadComponent: () => import('../features/relationships/ui/check-in-panel').then(m => m.CheckInPanel) },
  ];
}
