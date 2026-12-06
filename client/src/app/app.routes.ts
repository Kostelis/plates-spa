import { Routes } from '@angular/router';
import { startPageGuard, startUrl } from './auth/guards';
import { ClientList } from './clients/client-list';
import { Login } from './login/login';
import { Welcome } from './welcome/welcome';
import { Workout } from './workout/workout';

export const routes: Routes = [
  { path: 'login', component: Login, title: 'Prisijungimas · Plates' },
  { path: 'workout', component: Workout, canActivate: [startPageGuard], runGuardsAndResolvers: 'always', title: 'Treniruotė · Plates' },
  { path: 'clients', component: ClientList, canActivate: [startPageGuard], runGuardsAndResolvers: 'always', title: 'Klientai · Plates' },
  { path: 'welcome', component: Welcome, canActivate: [startPageGuard], runGuardsAndResolvers: 'always', title: 'Plates' },
  { path: '', pathMatch: 'full', redirectTo: () => startUrl() },
  { path: '**', redirectTo: () => startUrl() },
];
