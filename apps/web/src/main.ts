import { Component, isDevMode, LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import localeFa from '@angular/common/locales/fa';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideServiceWorker } from '@angular/service-worker';
import colors from '../../../design/tokens/colors.json';

@Component({
  selector: 'pertime-admin',
  host: { '[style.--brand-text]': 'brandText' },
  template: `
    <main>
      <img src="icons/pertime-192.png" alt="" width="80" height="80">
      <h1>پنل مدیریت پرتایم</h1>
    </main>
  `,
})
class AdminShell {
  protected readonly brandText = colors.navy;
}

registerLocaleData(localeFa);
bootstrapApplication(AdminShell, {
  providers: [
    provideHttpClient(),
    { provide: LOCALE_ID, useValue: 'fa' },
    provideServiceWorker('ngsw-worker.js', { enabled: !isDevMode() }),
  ],
}).catch(console.error);
