import { bootstrapPanel } from './panels/panel-bootstrap';
import { providerRoutes } from './panels/provider-routes';

bootstrapPanel([
  { path: '', redirectTo: '/provider/onboarding', pathMatch: 'full' },
  ...providerRoutes,
  { path: '**', redirectTo: '/provider/onboarding' },
], 'provider');
