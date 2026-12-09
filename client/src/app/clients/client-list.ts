import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClientsClient, ClientSummaryResponse, InvitationsClient } from '../api/plates-api';
import { messageOf, toPageError, UNREACHABLE } from '../api/api-errors';
import { InvitationLink } from '../shared/invitation-link';

/**
 * The coach's start page: their own clients, each with the active program and the Stuck count, and „Pakviesti klientą“
 * (POST /invitations for the caller as the coach), which shows the link to send.
 */
@Component({
  selector: 'app-client-list',
  imports: [RouterLink, InvitationLink],
  templateUrl: './client-list.html',
  styleUrl: './client-list.css',
})
export class ClientList {
  private readonly api = inject(ClientsClient);
  private readonly invitations = inject(InvitationsClient);

  /** Null while loading. */
  protected readonly clients = signal<ClientSummaryResponse[] | null>(null);
  protected readonly loadError = signal<string | null>(null);

  protected readonly inviting = signal(false);
  protected readonly inviteError = signal<string | null>(null);
  protected readonly inviteLink = signal<string | null>(null);

  constructor() {
    this.api.clients().subscribe({
      next: (clients) => this.clients.set(clients),
      error: (error: unknown) => this.loadError.set(toPageError(error).message ?? UNREACHABLE),
    });
  }

  /** No `coachId`: the API makes the calling coach the client's coach. */
  protected inviteClient(): void {
    this.inviting.set(true);
    this.inviteError.set(null);
    this.inviteLink.set(null);
    this.invitations.invitationsPOST({ role: 'client' }).subscribe({
      next: (created) => {
        this.inviting.set(false);
        this.inviteLink.set(created.link);
      },
      error: (error: unknown) => {
        this.inviting.set(false);
        this.inviteError.set(messageOf(toPageError(error)));
      },
    });
  }
}
