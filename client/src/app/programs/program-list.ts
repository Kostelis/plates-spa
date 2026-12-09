import { formatDate } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ProgramResponse, ProgramsClient } from '../api/plates-api';
import { messageOf, toPageError } from '../api/api-errors';
import { APP_LOCALE } from '../../locale';

/** The coach's own programs (`/programs`, GET /programs, newest first as the API orders them) with links to edit and create. */
@Component({
  selector: 'app-program-list',
  imports: [RouterLink],
  templateUrl: './program-list.html',
  styleUrl: './program-list.css',
})
export class ProgramList {
  private readonly api = inject(ProgramsClient);

  /** Null while loading. */
  protected readonly programs = signal<ProgramResponse[] | null>(null);
  protected readonly loadError = signal<string | null>(null);

  constructor() {
    this.api.programsAll().subscribe({
      next: (programs) => this.programs.set(programs),
      error: (error: unknown) => this.loadError.set(messageOf(toPageError(error))),
    });
  }

  /** The creation day in the browser's time zone, as „2026-12-05“. */
  protected formatCreated(createdAt: string): string {
    return formatDate(createdAt, 'yyyy-MM-dd', APP_LOCALE);
  }
}
