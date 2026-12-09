import { formatDate } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, EMPTY, map, Observable, of, switchMap } from 'rxjs';
import { AccountsClient, ApiException, InvitationLookupResponse, InvitationsClient } from '../api/plates-api';
import { toPageError, UNREACHABLE } from '../api/api-errors';
import { startPageFor } from '../auth/guards';
import { Session } from '../auth/session';
import { APP_LOCALE } from '../../locale';

type Page =
  | { state: 'loading' }
  /** The link cannot be used (not found, used, expired, revoked) or the lookup failed: the message, no form. */
  | { state: 'closed'; message: string }
  | { state: 'open'; invitation: InvitationLookupResponse }
  /** The accept succeeded but GET /me did not: the user exists and the link is used, so only login is left. */
  | { state: 'created' };

/** The accept request's fields, named as the API keys its field errors. */
type Field = 'name' | 'email' | 'password';

const emptyTexts: Record<Field, string> = {
  name: 'Įveskite vardą',
  email: 'Įveskite el. paštą',
  password: 'Įveskite slaptažodį',
};

const roleNames: Record<string, string> = { client: 'klientas', coach: 'treneris', owner: 'savininkas' };

/** The accept answers that mean the link died meanwhile: not found (404), used (409), expired or revoked (410). */
const unusableStatuses = [404, 409, 410];

/**
 * The public page an Invitation link opens (`/invite/:token`): which Gym and role(s), then name, email and password.
 * Joining signs the new user in exactly as login does (the token, then GET /me) and replaces any session in the tab;
 * until the accept succeeds, an existing session is left alone. Both API calls go without a token (the interceptor).
 */
@Component({
  selector: 'app-accept-invitation',
  imports: [RouterLink],
  templateUrl: './accept-invitation.html',
  styleUrl: './accept-invitation.css',
})
export class AcceptInvitation {
  private readonly invitations = inject(InvitationsClient);
  private readonly accounts = inject(AccountsClient);
  private readonly router = inject(Router);
  private readonly session = inject(Session);
  private readonly route = inject(ActivatedRoute);

  protected readonly page = signal<Page>({ state: 'loading' });
  protected readonly values = signal<Record<Field, string>>({ name: '', email: '', password: '' });
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  /** The 400's messages keyed by field; a field's own are cleared when it is edited. */
  protected readonly serverErrors = signal<Partial<Record<string, string[]>>>({});
  protected readonly error = signal<string | null>(null);

  constructor() {
    // An expired session is ended quietly: the public calls skip the interceptor's expiry check, and the header would
    // otherwise keep showing the old user above the invitation.
    if (this.session.isExpired()) {
      this.session.signOut();
    }

    // The router reuses this component when a second link is opened in the same tab, so each token starts afresh.
    this.route.paramMap
      .pipe(
        switchMap((params) => {
          this.reset();
          return this.invitations.invitationsGET(params.get('token') ?? '').pipe(
            map((invitation): Page => ({ state: 'open', invitation })),
            catchError((error: unknown) =>
              of<Page>({ state: 'closed', message: toPageError(error).message ?? UNREACHABLE }),
            ),
          );
        }),
      )
      .subscribe((page) => this.page.set(page));
  }

  /** „Rolė: klientas“, „Rolės: treneris, savininkas“, in the API's order. */
  protected rolesText(roles: readonly string[]): string {
    const names = roles.map((role) => roleNames[role] ?? role).join(', ');
    return `${roles.length === 1 ? 'Rolė' : 'Rolės'}: ${names}`;
  }

  /** „2026-12-16 14:00“ in the browser's time zone. */
  protected formatExpiry(expiresAt: string): string {
    return formatDate(expiresAt, 'yyyy-MM-dd HH:mm', APP_LOCALE);
  }

  /** The empty-field text after a submit, otherwise the server's messages for the field. */
  protected errorsFor(field: Field): string[] {
    if (this.submitted() && this.valueToSend(field) === '') {
      return [emptyTexts[field]];
    }
    return this.serverErrors()[field] ?? [];
  }

  protected onInput(field: Field, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.values.update((values) => ({ ...values, [field]: value }));
    this.serverErrors.update((errors) => ({ ...errors, [field]: undefined }));
  }

  protected submit(event: Event): void {
    event.preventDefault();
    this.submitted.set(true);
    this.serverErrors.set({});
    this.error.set(null);
    const name = this.valueToSend('name');
    const email = this.valueToSend('email');
    const password = this.valueToSend('password');
    if (name === '' || email === '' || password === '') {
      return;
    }

    this.busy.set(true);
    const token = this.route.snapshot.paramMap.get('token') ?? '';
    this.invitations
      .accept(token, { name, email, password })
      .pipe(
        switchMap((login) => {
          // Stored first, replacing any session in the tab, so that the interceptor sends the new token with GET /me.
          this.session.begin(login.token, login.expiresAt);
          return this.accounts.me().pipe(catchError((error: unknown) => this.showCreated(error)));
        }),
      )
      .subscribe({
        next: (me) => {
          this.session.setUser(me);
          void this.router.navigateByUrl(startPageFor(me.roles));
        },
        // Only the accept's own failures: GET /me's are handled by showCreated.
        error: (error: unknown) => {
          this.busy.set(false);
          const pageError = toPageError(error);
          if (error instanceof ApiException && unusableStatuses.includes(error.status)) {
            this.page.set({ state: 'closed', message: pageError.message ?? UNREACHABLE });
          } else if (pageError.fieldErrors) {
            this.serverErrors.set(pageError.fieldErrors);
            this.error.set(pageError.message ?? null);
          } else {
            this.error.set(pageError.message ?? UNREACHABLE);
          }
        },
      });
  }

  /**
   * GET /me failed after the user was created: the half-begun session ends, as on the login page, and the form
   * closes, since a second accept would only answer „Kvietimas jau panaudotas“. After a 401 the interceptor has already
   * opened the login page with „Sesija baigėsi…“; that notice stays.
   */
  private showCreated(error: unknown): Observable<never> {
    this.session.signOut();
    if (!(error instanceof ApiException && error.status === 401)) {
      this.session.clearNotice();
    }
    this.page.set({ state: 'created' });
    return EMPTY;
  }

  private reset(): void {
    this.page.set({ state: 'loading' });
    this.values.set({ name: '', email: '', password: '' });
    this.submitted.set(false);
    this.busy.set(false);
    this.serverErrors.set({});
    this.error.set(null);
  }

  /** Name and email as sent (trimmed); the password exactly as typed. */
  private valueToSend(field: Field): string {
    const value = this.values()[field];
    return field === 'password' ? value : value.trim();
  }
}
