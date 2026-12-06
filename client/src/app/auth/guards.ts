import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateFn, Router } from '@angular/router';
import { Session } from './session';

/** Coach (also an owner who coaches) → client list; client → workout; any other role → the no-pages-yet page. */
export function startPageFor(roles: readonly string[]): string {
  if (roles.includes('coach')) {
    return '/clients';
  }
  if (roles.includes('client')) {
    return '/workout';
  }
  return '/welcome';
}

/** Where `''` and unknown paths lead: the user's start page, or login when signed out. */
export function startUrl(): string {
  const user = inject(Session).user();
  return user ? startPageFor(user.roles) : '/login';
}

/**
 * Lets a signed-in user open only their own start page; anyone else goes to login or their own start page.
 * Convenience only: the API checks every permission and the Gym from the JWT.
 */
export const startPageGuard: CanActivateFn = (route: ActivatedRouteSnapshot) => {
  const session = inject(Session);
  const router = inject(Router);

  if (session.isExpired()) {
    session.expire();
    return router.parseUrl('/login');
  }
  const user = session.user();
  if (!user) {
    return router.parseUrl('/login');
  }

  const startPage = startPageFor(user.roles);
  return `/${route.routeConfig?.path}` === startPage ? true : router.parseUrl(startPage);
};
