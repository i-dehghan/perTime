import { Component, LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import localeFa from '@angular/common/locales/fa';
import { bootstrapApplication } from '@angular/platform-browser';
import colors from '../../../design/tokens/colors.json';

@Component({
  selector: 'pertime-admin',
  host: { '[style.--brand-text]': 'brandText' },
  template: '<main><h1>پنل مدیریت پرتایم</h1></main>',
})
class AdminShell {
  protected readonly brandText = colors.navy;
}

registerLocaleData(localeFa);
bootstrapApplication(AdminShell, {
  providers: [provideHttpClient(), { provide: LOCALE_ID, useValue: 'fa' }],
}).catch(console.error);
