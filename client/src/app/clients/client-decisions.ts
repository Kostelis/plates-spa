import { formatDate } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, forkJoin, map, Observable, of } from 'rxjs';
import { ClientsClient, DecisionCode, WorkoutResponse } from '../api/plates-api';
import { toPageError, UNREACHABLE } from '../api/api-errors';
import { decisionLabel } from '../shared/decision-labels';
import { formatRecord, formatWeight } from '../shared/weight';
import { APP_LOCALE } from '../../locale';

type Page =
  | { state: 'loading' }
  | { state: 'error'; message: string }
  /** `name` is undefined only when the list lacks the client although its decisions loaded (a race; known limit). */
  | { state: 'ready'; name: string | undefined; workouts: WorkoutResponse[] };

/** One request's outcome: its value, or the message the page shows for its error. */
type Loaded<T> = { ok: true; value: T } | { ok: false; message: string };

function settled<T>(request: Observable<T>): Observable<Loaded<T>> {
  return request.pipe(
    map((value): Loaded<T> => ({ ok: true, value })),
    catchError((error: unknown) => of<Loaded<T>>({ ok: false, message: toPageError(error).message ?? UNREACHABLE })),
  );
}

/**
 * A client's decisions for their coach: every saved workout, newest first as the API orders it, with each exercise's
 * new Target, decision, reason, Failure counter and Record. The name comes from GET /clients, since the decisions
 * response has none (no backend change). Both requests run at once; the page decides once both have answered, and
 * the decisions' error wins over the list's.
 */
@Component({
  selector: 'app-client-decisions',
  imports: [RouterLink],
  templateUrl: './client-decisions.html',
  styleUrl: './client-decisions.css',
})
export class ClientDecisions {
  private readonly api = inject(ClientsClient);

  protected readonly page = signal<Page>({ state: 'loading' });

  protected readonly decisionLabel = decisionLabel;
  protected readonly formatWeight = formatWeight;
  protected readonly formatRecord = formatRecord;
  protected readonly Limit = DecisionCode.Limit;

  constructor() {
    // Read once: the component is created for each client opened (no link goes from one client to another), so a
    // same-URL navigation runs the guard again but does not fetch again.
    const clientId = inject(ActivatedRoute).snapshot.paramMap.get('clientId') ?? '';

    forkJoin([settled(this.api.decisions(clientId)), settled(this.api.clients())]).subscribe(([decisions, clients]) => {
      if (!decisions.ok) {
        this.page.set({ state: 'error', message: decisions.message });
      } else if (!clients.ok) {
        this.page.set({ state: 'error', message: clients.message });
      } else {
        const name = clients.value.find((client) => client.clientId === clientId)?.displayName;
        this.page.set({ state: 'ready', name, workouts: decisions.value });
      }
    });
  }

  /** „2026 m. gruodžio 6 d.“; a `yyyy-MM-dd` string is read as a local date, so it never shifts by a day. */
  protected formatDay(date: string): string {
    return formatDate(date, 'longDate', APP_LOCALE);
  }
}
