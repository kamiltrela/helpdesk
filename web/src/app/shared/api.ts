import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Dashboard, Priority, Role, TicketDetail, TicketStatus, TicketSummary, User, Comment } from './types';

@Injectable({ providedIn: 'root' })
export class Api {
  private http = inject(HttpClient);

  me() { return this.http.get<User>('/api/auth/me'); }
  login(email: string, password: string) { return this.http.post<User>('/api/auth/login', { email, password }); }
  demoLogin(role: Role) { return this.http.post<User>(`/api/auth/demo/${role}`, null); }
  logout() { return this.http.post<void>('/api/auth/logout', null); }

  tickets(queue: string, q = '') { return this.http.get<TicketSummary[]>('/api/tickets', { params: { queue, q } }); }
  ticket(id: number) { return this.http.get<TicketDetail>(`/api/tickets/${id}`); }
  createTicket(title: string, description: string, priority: Priority) {
    return this.http.post<TicketSummary>('/api/tickets', { title, description, priority });
  }
  updateTicket(id: number, changes: { status?: TicketStatus; priority?: Priority; assigneeId?: number; unassign?: boolean }) {
    return this.http.patch<TicketSummary>(`/api/tickets/${id}`, changes);
  }
  comment(id: number, body: string, isInternal: boolean) {
    return this.http.post<Comment>(`/api/tickets/${id}/comments`, { body, isInternal });
  }

  dashboard() { return this.http.get<Dashboard>('/api/dashboard'); }
  users() { return this.http.get<User[]>('/api/users'); }
  setRole(id: number, role: Role) { return this.http.patch<User>(`/api/users/${id}/role`, { role }); }
}
