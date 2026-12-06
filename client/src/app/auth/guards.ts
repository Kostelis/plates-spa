import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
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

type Role = 'coach' | 'client';

/**
 * Lets a signed-in user open a page only when `allows(roles)`; a signed-out user goes to login (an expired
 * session ends first, with its notice), anyone else to their own start page.
 * Convenience only: the API checks every permission and the Gym from the JWT.
 */
function guardFor(allows: (roles: readonly string[]) => boolean): CanActivateFn {
  return () => {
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
    return allows(user.roles) ? true : router.parseUrl(startPageFor(user.roles));
  };
}

/** For a page of one role, e.g. `roleGuard('coach')` on the coach's pages. */
export function roleGuard(role: Role): CanActivateFn {
  return guardFor((roles) => roles.includes(role));
}

/** For the no-pages-yet page: users with neither the coach nor the client role. */
export const noPagesYetGuard: CanActivateFn = guardFor(
  (roles) => !roles.includes('coach') && !roles.includes('client'),
);
