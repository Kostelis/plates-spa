import { Routes } from '@angular/router';
import { noPagesYetGuard, roleGuard, startUrl } from './auth/guards';
import { ClientDecisions } from './clients/client-decisions';
import { ClientList } from './clients/client-list';
import { Login } from './login/login';
import { Welcome } from './welcome/welcome';
import { Workout } from './workout/workout';

export const routes: Routes = [
  { path: 'login', component: Login, title: 'Prisijungimas · Plates' },
  { path: 'workout', component: Workout, canActivate: [roleGuard('client')], runGuardsAndResolvers: 'always', title: 'Treniruotė · Plates' },
  { path: 'clients', component: ClientList, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Klientai · Plates' },
  { path: 'clients/:clientId', component: ClientDecisions, canActivate: [roleGuard('coach')], runGuardsAndResolvers: 'always', title: 'Kliento sprendimai · Plates' },
  { path: 'welcome', component: Welcome, canActivate: [noPagesYetGuard], runGuardsAndResolvers: 'always', title: 'Plates' },
  { path: '', pathMatch: 'full', redirectTo: () => startUrl() },
  { path: '**', redirectTo: () => startUrl() },
];
