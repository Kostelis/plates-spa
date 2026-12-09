import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Role } from './auth/guards';
import { Session } from './auth/session';

/** The header's page links in this order; each shows for users with its role. */
const pageLinks: readonly { role: Role; url: string; label: string }[] = [
  { role: 'client', url: '/workout', label: 'Treniruotė' },
  { role: 'coach', url: '/clients', label: 'Klientai' },
  { role: 'coach', url: '/programs', label: 'Programos' },
  { role: 'owner', url: '/gym', label: 'Sporto salė' },
  { role: 'platform-admin', url: '/admin/gyms', label: 'Sporto salės' },
];

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly session = inject(Session);
  private readonly router = inject(Router);

  protected readonly links = computed(() => {
    const roles = this.session.user()?.roles ?? [];
    return pageLinks.filter((link) => roles.includes(link.role));
  });

  protected signOut(): void {
    this.session.signOut();
    void this.router.navigateByUrl('/login');
  }
}
