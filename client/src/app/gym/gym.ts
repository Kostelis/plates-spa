import { formatDate } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { catchError, EMPTY, Observable, startWith, Subject, switchMap } from 'rxjs';
import { ApiException, CoachResponse, GymClient, GymUsageResponse, InvitationResponse, InvitationsClient } from '../api/plates-api';
import { messageOf, toPageError, UNREACHABLE } from '../api/api-errors';
import { Session } from '../auth/session';
import { InvitationLink } from '../shared/invitation-link';
import { planLabel } from '../shared/plans';
import { APP_LOCALE } from '../../locale';

const roleNames: Record<string, string> = { client: 'Klientas', coach: 'Treneris', owner: 'Savininkas' };

/** The link just issued, with the box's label for its role. */
interface IssuedLink {
  label: string;
  link: string;
}

/**
 * The owner's start page (`/gym`): the Gym's Plan and client count (GET /gym), a coach or a client invited for a chosen
 * coach of the Gym (POST /invitations; the coaches from GET /coaches), and the pending Invitations (GET /invitations)
 * with „Atšaukti“ (DELETE /invitations/{id}). Each created or revoked Invitation reloads the count and the list. The API
 * checks every rule, including the Plan's limit and „Pasirinkite trenerį“.
 */
@Component({
  selector: 'app-gym',
  imports: [InvitationLink],
  templateUrl: './gym.html',
  styleUrl: './gym.css',
})
export class Gym {
  private readonly gym = inject(GymClient);
  private readonly invitationsApi = inject(InvitationsClient);
  private readonly session = inject(Session);

  /** Null while loading. */
  protected readonly usage = signal<GymUsageResponse | null>(null);
  protected readonly coaches = signal<CoachResponse[]>([]);
  protected readonly invitations = signal<InvitationResponse[] | null>(null);
  /** The first load failed: the page shows only this. */
  protected readonly loadError = signal<string | null>(null);
  /** A reload after a change failed: shown above the list, the rest of the page (and a new link) stays. */
  protected readonly reloadError = signal<string | null>(null);
  private readonly reloads = new Subject<void>();

  /** The chosen coach's ID; empty when none is chosen. */
  protected readonly coachId = signal('');
  protected readonly busy = signal(false);
  protected readonly inviteError = signal<string | null>(null);
  protected readonly coachErrors = signal<string[]>([]);
  protected readonly issued = signal<IssuedLink | null>(null);

  /** The Invitation whose revoke is waiting for the API; every „Atšaukti“ is disabled meanwhile. */
  protected readonly revoking = signal<string | null>(null);
  protected readonly revokeError = signal<string | null>(null);

  protected readonly planLabel = planLabel;

  constructor() {
    // The count and the list load now and again after each change; switchMap drops an older answer still on its way.
    const loads = this.reloads.pipe(startWith(undefined));
    loads.pipe(switchMap(() => this.loading(this.gym.gym()))).subscribe((usage) => this.usage.set(usage));
    loads
      .pipe(switchMap(() => this.loading(this.invitationsApi.invitationsAll())))
      .subscribe((invitations) => this.invitations.set(invitations));
    this.gym.coaches().subscribe({
      next: (coaches) => {
        this.coaches.set(coaches);
        // An owner who is also a coach invites for themselves unless they choose another coach.
        const user = this.session.user();
        if (user?.roles.includes('coach') && coaches.some((coach) => coach.id === user.userId)) {
          this.coachId.set(user.userId ?? '');
        }
      },
      error: (error: unknown) => this.failLoad(error),
    });
  }

  /** Reloads the client count and the pending Invitations, after an Invitation is created or revoked (or a revoke failed). */
  private reload(): void {
    this.reloadError.set(null);
    this.reloads.next();
  }

  /** A load whose failure is reported and swallowed, so later reloads still run. */
  private loading<T>(request: Observable<T>): Observable<T> {
    return request.pipe(
      catchError((error: unknown) => {
        this.failLoad(error);
        return EMPTY;
      }),
    );
  }

  private failLoad(error: unknown): void {
    const message = toPageError(error).message ?? UNREACHABLE;
    if (this.usage() === null || this.invitations() === null) {
      this.loadError.set(message);
    } else {
      this.reloadError.set(message);
    }
  }

  /** „Klientai: 1, laukiantys kvietimai: 1, iš viso 2 iš 5“; without „iš {limit}“ when the Plan has no limit (null). */
  protected usageText(usage: GymUsageResponse): string {
    const text = `Klientai: ${usage.clientUsers}, laukiantys kvietimai: ${usage.pendingClientInvitations}, iš viso ${usage.clientCount}`;
    return usage.clientLimit == null ? text : `${text} iš ${usage.clientLimit}`;
  }

  protected roleText(invitation: InvitationResponse): string {
    return invitation.roles.map((role) => roleNames[role] ?? role).join(', ');
  }

  protected formatExpiry(expiresAt: string): string {
    return formatDate(expiresAt, 'yyyy-MM-dd HH:mm', APP_LOCALE);
  }

  protected onCoachChange(event: Event): void {
    this.coachId.set((event.target as HTMLSelectElement).value);
    this.coachErrors.set([]);
  }

  protected inviteCoach(): void {
    this.invite({ role: 'coach' }, 'Trenerio kvietimo nuoroda');
  }

  /** Without a chosen coach the body has no `coachId`, and the API decides (the caller, or „Pasirinkite trenerį“). */
  protected inviteClient(): void {
    const coachId = this.coachId();
    this.invite(coachId === '' ? { role: 'client' } : { role: 'client', coachId }, 'Kliento kvietimo nuoroda');
  }

  private invite(body: { role: string; coachId?: string }, label: string): void {
    this.busy.set(true);
    this.inviteError.set(null);
    this.coachErrors.set([]);
    this.issued.set(null);
    this.invitationsApi.invitationsPOST(body).subscribe({
      next: (created) => {
        this.busy.set(false);
        this.issued.set({ label, link: created.link });
        this.reload();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const pageError = toPageError(error);
        const coachMessages = pageError.fieldErrors?.['coachId'] ?? [];
        this.coachErrors.set(coachMessages);
        this.inviteError.set(coachMessages.length > 0 ? null : messageOf(pageError));
      },
    });
  }

  protected revoke(invitation: InvitationResponse): void {
    this.revoking.set(invitation.id);
    this.revokeError.set(null);
    this.invitationsApi.invitationsDELETE(invitation.id).subscribe({
      next: () => {
        this.revoking.set(null);
        this.reload();
      },
      error: (error: unknown) => {
        this.revoking.set(null);
        this.revokeError.set(messageOf(toPageError(error)));
        // Already accepted, revoked or expired elsewhere (400), or gone (404): the row is out of date.
        if (error instanceof ApiException && (error.status === 400 || error.status === 404)) {
          this.reload();
        }
      },
    });
  }
}
