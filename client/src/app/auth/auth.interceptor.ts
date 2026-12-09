import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Session } from './session';

/**
 * Adds the tab's token to every API request except the public ones. An expired token, or a 401 answer, ends the
 * session and opens the login page with the expiry notice.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const router = inject(Router);
  const token = session.token();
  if (isPublic(request) || token === null) {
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

/**
 * The anonymous calls: login, and an Invitation link's lookup (`GET /invitations/{token}`) and accept
 * (`POST /invitations/{token}/accept`). They work in a tab signed in as anyone, or with an expired session, so they
 * never carry its token. The inviter's calls on the same path (the list, creating, `DELETE /invitations/{id}`) do.
 */
function isPublic(request: HttpRequest<unknown>): boolean {
  const url = request.url;
  return (
    url.endsWith('/auth/login') ||
    (request.method === 'GET' && /\/invitations\/[^/]+$/.test(url)) ||
    (request.method === 'POST' && /\/invitations\/[^/]+\/accept$/.test(url))
  );
}
