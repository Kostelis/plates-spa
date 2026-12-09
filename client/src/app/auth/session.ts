import { computed, Injectable, signal } from '@angular/core';
import { MeResponse } from '../api/plates-api';

const storageKey = 'plates.session';

export const EXPIRED_NOTICE = 'Sesija baigėsi. Prisijunkite iš naujo.';

export interface SessionUser {
  /** Absent in a session stored before slice 07 (step 7); the owner's coach select then preselects nobody. */
  userId?: string;
  displayName: string;
  roles: string[];
  gymName?: string;
}

interface StoredSession {
  token: string;
  expiresAt: string;
  user?: SessionUser;
}

/**
 * The signed-in user of this browser tab, kept in sessionStorage: a reload keeps it, closing the tab ends it,
 * and two tabs can hold two users. The JWT is never decoded; the user's data comes from GET /me.
 */
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly stored = signal<StoredSession | null>(readStored());

  /** Null until GET /me has answered: a session without a user counts as signed out. */
  readonly user = computed(() => this.stored()?.user ?? null);
  readonly token = computed(() => this.stored()?.token ?? null);

  private readonly noticeText = signal<string | null>(null);

  /** Why the user is on the login page after the session ended on its own; cleared by the next attempt. */
  readonly notice = this.noticeText.asReadonly();

  isExpired(): boolean {
    const stored = this.stored();
    return stored !== null && Date.parse(stored.expiresAt) <= Date.now();
  }

  begin(token: string, expiresAt: string): void {
    this.clearNotice();
    this.write({ token, expiresAt });
  }

  setUser(me: MeResponse): void {
    const stored = this.stored();
    if (stored) {
      this.write({ ...stored, user: { userId: me.userId, displayName: me.displayName, roles: me.roles, gymName: me.gym?.name } });
    }
  }

  signOut(): void {
    sessionStorage.removeItem(storageKey);
    this.stored.set(null);
  }

  expire(): void {
    this.signOut();
    this.noticeText.set(EXPIRED_NOTICE);
  }

  clearNotice(): void {
    this.noticeText.set(null);
  }

  private write(session: StoredSession): void {
    sessionStorage.setItem(storageKey, JSON.stringify(session));
    this.stored.set(session);
  }
}

function readStored(): StoredSession | null {
  try {
    const text = sessionStorage.getItem(storageKey);
    return text ? (JSON.parse(text) as StoredSession) : null;
  } catch {
    return null;
  }
}
