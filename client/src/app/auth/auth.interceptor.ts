import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Session } from './session';

/**
 * Adds the tab's token to every API request except login. An expired token, or a 401 answer, ends the session
 * and opens the login page with the expiry notice.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const router = inject(Router);
  const token = session.token();
  if (request.url.endsWith('/auth/login') || token === null) {
    return next(request);
  }

  const endSession = () => {
    session.expire();
    void router.navigateByUrl('/login');
  };

  if (session.isExpired()) {
    endSession();
    return throwError(() => new HttpErrorResponse({ status: 401, url: request.url }));
  }

  return next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401) {
        endSession();
      }
      return throwError(() => error);
    }),
  );
};
