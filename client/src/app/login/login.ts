import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { switchMap } from 'rxjs';
import { AccountsClient } from '../api/plates-api';
import { toPageError, UNREACHABLE } from '../api/api-errors';
import { startPageFor } from '../auth/guards';
import { Session } from '../auth/session';

@Component({
  selector: 'app-login',
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private readonly accounts = inject(AccountsClient);
  private readonly router = inject(Router);
  protected readonly session = inject(Session);

  protected readonly email = signal('');
  protected readonly password = signal('');
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected onInput(target: 'email' | 'password', event: Event): void {
    this[target].set((event.target as HTMLInputElement).value);
  }

  protected submit(event: Event): void {
    event.preventDefault();
    this.submitted.set(true);
    this.error.set(null);
    const email = this.email().trim();
    const password = this.password();
    if (email === '' || password === '') {
      return;
    }

    this.busy.set(true);
    this.accounts
      .login({ email, password })
      .pipe(
        switchMap((login) => {
          // Stored first, so that the interceptor sends the token with GET /me.
          this.session.begin(login.token, login.expiresAt);
          return this.accounts.me();
        }),
      )
      .subscribe({
        next: (me) => {
          this.session.setUser(me);
          void this.router.navigateByUrl(startPageFor(me.roles));
        },
        error: (error: unknown) => {
          this.session.signOut();
          this.busy.set(false);
          this.error.set(toPageError(error).message ?? UNREACHABLE);
        },
      });
  }
}
