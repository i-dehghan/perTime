import { bootstrapPanel } from './panels/panel-bootstrap';
import { adminRoutes } from './panels/admin-routes';

bootstrapPanel([
  { path: '', redirectTo: '/admin/login', pathMatch: 'full' },
  ...adminRoutes,
  { path: '**', redirectTo: '/admin/login' },
], 'admin');
