import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withRouterConfig } from '@angular/router';

import { APP_LOCALE } from '../locale';
import { API_BASE_URL } from './api/plates-api';
import { routes } from './app.routes';
import { authInterceptor } from './auth/auth.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Opening the page already shown still runs its guard, so an expired session ends there too.
    provideRouter(routes, withRouterConfig({ onSameUrlNavigation: 'reload' })),
    provideHttpClient(withInterceptors([authInterceptor])),
    // The browser calls the API on its own origin under /api; ng serve's proxy and nginx strip the prefix.
    { provide: API_BASE_URL, useValue: '/api' },
    { provide: LOCALE_ID, useValue: APP_LOCALE },
  ],
};
