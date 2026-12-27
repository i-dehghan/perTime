import { Component, inject, isDevMode, LOCALE_ID, signal } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { HttpErrorResponse, HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import localeFa from '@angular/common/locales/fa';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideServiceWorker } from '@angular/service-worker';
import { CanActivateFn, NavigationEnd, NavigationError, provideRouter, Router, RouterLink, RouterOutlet, Routes, withHashLocation } from '@angular/router';
import { REACHABILITY_PORT } from '../features/shared/infrastructure/http-reachability';
import { AccountRole, IDENTITY_SESSION } from '../features/access/infrastructure/http-identity';
import { PwaStatus } from '../features/shared/ui/pwa-status';

@Component({
  selector: 'pertime-admin',
  imports: [RouterOutlet, PwaStatus, RouterLink],
  template: '<pertime-pwa-status/>@if(navigationFailed()){<main dir="rtl" style="padding:24px;text-align:center"><p role="alert">بارگذاری صفحه ناموفق بود. لطفاً صفحه را دوباره بارگذاری کنید.</p><button type="button" (click)="reload()">تلاش مجدد</button> <a routerLink="/">انتخاب پنل</a></main>}<router-outlet />',
})
class AppShell {
  readonly navigationFailed=signal(false);
  constructor(){
    inject(Router).events.subscribe(event=>{
      if(event instanceof NavigationError)this.navigationFailed.set(true);
      else if(event instanceof NavigationEnd)this.navigationFailed.set(false);
    });
  }
  reload(){window.location.reload();}
}

// This header selects a cookie, never grants a role. The API checks the signed ticket.
const panelContext = (fixedRole: AccountRole | null):HttpInterceptorFn => (request,next)=>{
  const role=fixedRole ?? window.location.hash.match(/^#\/(customer|provider|admin)(?:[/?#]|$)/)?.[1];
  if(role&&request.url.startsWith('/api/v1/')&&(fixedRole!==null || !request.headers.has('X-PerTime-Panel')))
    return next(request.clone({setHeaders:{'X-PerTime-Panel':role}}));
  return next(request);
};

const localPanelGuard:CanActivateFn=async(route)=>{
  const role=route.routeConfig?.path?.split('/')[0] as AccountRole;
  const reachability=inject(REACHABILITY_PORT),identity=inject(IDENTITY_SESSION),router=inject(Router);
  try{
    const status=await reachability.status();
    if(!status.localAcceptance)return true;
    const me=await identity.me(role);
    return me.role===role||router.createUrlTree(['/',role,'login']);
  }catch(error){
    if(error instanceof HttpErrorResponse&&[401,403].includes(error.status))
      return router.createUrlTree(['/',role,'login']);
    // Connection failures render the existing retryable panel error, not a false logout.
    return true;
  }
};

export function bootstrapPanel(routes: Routes, fixedRole: AccountRole | null = null) {
  registerLocaleData(localeFa);
  return bootstrapApplication(AppShell, {
  providers: [
    provideHttpClient(withInterceptors([panelContext(fixedRole)])),
    provideRouter(routes.map(route=>route.loadComponent&&/^(customer|provider|admin)(?:\/|$)/.test(route.path??'')&&!/\/(login|code|onboarding)$/.test(route.path??'')
      ? {...route,canActivate:[localPanelGuard]} : route), withHashLocation()),
    { provide: LOCALE_ID, useValue: 'fa' },
    provideServiceWorker('ngsw-worker.js', { enabled: !isDevMode(), registrationStrategy: 'registerWhenStable:5000' }),
  ],
}).catch(console.error);
}
