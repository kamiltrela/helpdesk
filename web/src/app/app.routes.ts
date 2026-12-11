import { Routes } from '@angular/router';
import { authGuard, staffGuard } from './shared/auth';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./pages/login').then((m) => m.Login) },
  {
    path: '',
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'tickets' },
      { path: 'tickets', loadComponent: () => import('./pages/tickets').then((m) => m.Tickets) },
      { path: 'tickets/new', loadComponent: () => import('./pages/new-ticket').then((m) => m.NewTicket) },
      { path: 'tickets/:id', loadComponent: () => import('./pages/ticket-detail').then((m) => m.TicketDetail) },
      { path: 'dashboard', canActivate: [staffGuard], loadComponent: () => import('./pages/dashboard').then((m) => m.Dashboard) },
      { path: 'users', canActivate: [staffGuard], loadComponent: () => import('./pages/users').then((m) => m.Users) },
    ],
  },
  { path: '**', redirectTo: '' },
];
