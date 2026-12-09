import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Session } from './session';

/** The roles that have pages; the names are the API's (`Roles.cs`). */
export type Role = 'client' | 'coach' | 'owner' | 'platform-admin';

/** First match: coach (also an owner who coaches) → client list; client → workout; owner → Gym; administrator → Gyms. */
const startPages: readonly { role: Role; url: string }[] = [
  { role: 'coach', url: '/clients' },
  { role: 'client', url: '/workout' },
  { role: 'owner', url: '/gym' },
  { role: 'platform-admin', url: '/admin/gyms' },
];

export function startPageFor(roles: readonly string[]): string {
  // Every user has one of these roles; login is only a fallback.
  return startPages.find((page) => roles.includes(page.role))?.url ?? '/login';
}

/** Where `''` and unknown paths lead: the user's start page, or login when signed out. */
export function startUrl(): string {
  const user = inject(Session).user();
  return user ? startPageFor(user.roles) : '/login';
}

/**
 * For a page of one role, e.g. `roleGuard('coach')` on the coach's pages. A signed-out user goes to login (an
 * expired session ends first, with its notice), a user without the role to their own start page.
 * Convenience only: the API checks every permission and the Gym from the JWT.
 */
export function roleGuard(role: Role): CanActivateFn {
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
    return user.roles.includes(role) ? true : router.parseUrl(startPageFor(user.roles));
  };
}
