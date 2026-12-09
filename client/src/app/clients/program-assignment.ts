import { Component, inject, linkedSignal, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { ClientsClient, ClientSummaryResponse, ProgramResponse, ProgramsClient } from '../api/plates-api';
import { messageOf, toPageError } from '../api/api-errors';
import { settled } from '../api/settled';

type Page =
  | { state: 'loading' }
  | { state: 'error'; message: string }
  /** The client is not in the coach's list (another coach's, another Gym's or a missing one). */
  | { state: 'notFound' }
  | { state: 'ready'; client: ClientSummaryResponse; programs: ProgramResponse[] };

/**
 * Assigning one of the coach's programs to a client (`/clients/:clientId/program`), reached from „Keisti programą“ in
 * the client list. The client's name and current program come from GET /clients, the programs from GET /programs (newest
 * first, as the API orders them). Both requests run at once; the page decides once both have answered, and the clients'
 * error wins. „Priskirti“ sends PUT /clients/{id}/program, then returns to /clients; the API's 404 and 409 show their
 * detail and keep the page.
 */
@Component({
  selector: 'app-program-assignment',
  imports: [RouterLink],
  templateUrl: './program-assignment.html',
  styleUrl: './program-assignment.css',
})
export class ProgramAssignment {
  private readonly clientsApi = inject(ClientsClient);
  private readonly programsApi = inject(ProgramsClient);
  private readonly router = inject(Router);

  private readonly clientId = inject(ActivatedRoute).snapshot.paramMap.get('clientId') ?? '';

  protected readonly page = signal<Page>({ state: 'loading' });
  /** The chosen program's ID: the current program once loaded, null when the client has none; the radios change it. */
  protected readonly selected = linkedSignal(() => {
    const p = this.page();
    return p.state === 'ready' ? (p.client.activeProgramId ?? null) : null;
  });
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);

  constructor() {
    forkJoin([settled(this.clientsApi.clients()), settled(this.programsApi.programsAll())]).subscribe(([clients, programs]) => {
      if (!clients.ok) {
        this.page.set({ state: 'error', message: clients.message });
        return;
      }
      if (!programs.ok) {
        this.page.set({ state: 'error', message: programs.message });
        return;
      }
      const client = clients.value.find((c) => c.clientId === this.clientId);
      if (!client) {
        this.page.set({ state: 'notFound' });
        return;
      }
      this.page.set({ state: 'ready', client, programs: programs.value });
    });
  }

  /** Assigning the current program again is allowed: its exercises start over, as the warning says. */
  protected assign(): void {
    const programId = this.selected();
    if (programId === null) {
      return;
    }
    this.saving.set(true);
    this.saveError.set(null);
    this.programsApi.program(this.clientId, { programId }).subscribe({
      next: () => void this.router.navigateByUrl('/clients'),
      error: (error: unknown) => {
        this.saving.set(false);
        this.saveError.set(messageOf(toPageError(error)));
      },
    });
  }
}
