import { registerLocaleData } from '@angular/common';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import localeDe from '@angular/common/locales/de';
import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideDefaultClient } from './api/generated';
import { routes } from './app.routes';

registerLocaleData(localeDe);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    // The generated client registers a class-based interceptor
    provideHttpClient(withInterceptorsFromDi()),
    // Same origin: the dev server proxies /api (proxy.conf.mjs)
    provideDefaultClient({ basePath: '' }),
    { provide: LOCALE_ID, useValue: 'de' },
  ],
};
