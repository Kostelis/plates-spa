import { Routes } from '@angular/router';
import { AdminGyms } from './admin/admin-gyms';
import { roleGuard, startUrl } from './auth/guards';
import { ClientDecisions } from './clients/client-decisions';
import { ClientList } from './clients/client-list';
import { ProgramAssignment } from './clients/program-assignment';
import { Gym } from './gym/gym';
import { AcceptInvitation } from './invite/accept-invitation';
import { Login } from './login/login';
import { ProgramForm } from './programs/program-form';
import { ProgramList } from './programs/program-list';
import { Workout } from './workout/workout';

export const routes: Routes = [
  { path: 'login', component: Login, title: 'Prisijungimas · Plates' },
  // Public, no guard: the invitee may be signed out, signed in as someone else, or have an expired session.
  { path: 'invite/:token', component: AcceptInvitation, title: 'Kvietimas · Plates' },
  { path: 'workout', component: Workout, canActivate: [roleGuard('client')], runGuardsAndResolvers: 'always', title: 'Treniruotė · Plates' },
  { path: 'clients', component: ClientList, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Klientai · Plates' },
  { path: 'clients/:clientId', component: ClientDecisions, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Kliento sprendimai · Plates' },
  { path: 'clients/:clientId/program', component: ProgramAssignment, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Programos priskyrimas · Plates' },
  { path: 'programs', component: ProgramList, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Programos · Plates' },
  { path: 'programs/new', component: ProgramForm, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Nauja programa · Plates' },
  { path: 'programs/:programId', component: ProgramForm, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Programos redagavimas · Plates' },
  { path: 'gym', component: Gym, canActivate: [roleGuard('owner')], runGuardsAndResolvers: 'always', title: 'Sporto salė · Plates' },
  { path: 'admin/gyms', component: AdminGyms, canActivate: [roleGuard('platform-admin')], runGuardsAndResolvers: 'always', title: 'Sporto salės · Plates' },
  { path: '', pathMatch: 'full', redirectTo: () => startUrl() },
  { path: '**', redirectTo: () => startUrl() },
];
