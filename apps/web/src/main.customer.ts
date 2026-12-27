import { bootstrapPanel } from './panels/panel-bootstrap';
import { customerRoutes } from './panels/customer-routes';

bootstrapPanel([
  { path: '', redirectTo: '/customer/login', pathMatch: 'full' },
  ...customerRoutes,
  { path: '**', redirectTo: '/customer/login' },
], 'customer');
