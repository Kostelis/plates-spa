import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClientsClient, ClientSummaryResponse } from '../api/plates-api';
import { toPageError, UNREACHABLE } from '../api/api-errors';

/** The coach's start page: their own clients, each with the active program and the Stuck count. */
@Component({
  selector: 'app-client-list',
  imports: [RouterLink],
  templateUrl: './client-list.html',
  styleUrl: './client-list.css',
})
export class ClientList {
  private readonly api = inject(ClientsClient);

  /** Null while loading. */
  protected readonly clients = signal<ClientSummaryResponse[] | null>(null);
  protected readonly loadError = signal<string | null>(null);

  constructor() {
    this.api.clients().subscribe({
      next: (clients) => this.clients.set(clients),
      error: (error: unknown) => this.loadError.set(toPageError(error).message ?? UNREACHABLE),
    });
  }
}
