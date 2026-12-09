import { Routes } from '@angular/router';
import { AdminGyms } from './admin/admin-gyms';
import { roleGuard, startUrl } from './auth/guards';
import { ClientDecisions } from './clients/client-decisions';
import { ClientList } from './clients/client-list';
import { Gym } from './gym/gym';
import { Login } from './login/login';
import { ProgramList } from './programs/program-list';
import { Workout } from './workout/workout';

export const routes: Routes = [
  { path: 'login', component: Login, title: 'Prisijungimas · Plates' },
  { path: 'workout', component: Workout, canActivate: [roleGuard('client')], runGuardsAndResolvers: 'always', title: 'Treniruotė · Plates' },
  { path: 'clients', component: ClientList, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Klientai · Plates' },
  { path: 'clients/:clientId', component: ClientDecisions, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Kliento sprendimai · Plates' },
  { path: 'programs', component: ProgramList, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Programos · Plates' },
  { path: 'gym', component: Gym, canActivate: [roleGuard('owner')], runGuardsAndResolvers: 'always', title: 'Sporto salė · Plates' },
  { path: 'admin/gyms', component: AdminGyms, canActivate: [roleGuard('platform-admin')], runGuardsAndResolvers: 'always', title: 'Sporto salės · Plates' },
  { path: '', pathMatch: 'full', redirectTo: () => startUrl() },
  { path: '**', redirectTo: () => startUrl() },
];
