import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../shared/api';
import { Auth } from '../shared/auth';
import { Role, User } from '../shared/types';

@Component({
  selector: 'app-users',
  imports: [FormsModule],
  template: `
    <h1>Users</h1>
    <table class="ticket-table">
      <thead><tr><th>Name</th><th>Email</th><th>Role</th></tr></thead>
      <tbody>
        @for (u of users(); track u.id) {
          <tr>
            <td>{{ u.name }}</td>
            <td class="muted">{{ u.email }}</td>
            <td>
              <select [ngModel]="u.role" (ngModelChange)="setRole(u, $event)" [disabled]="u.id === auth.user()?.id">
                @for (r of roles; track r) { <option [value]="r">{{ r }}</option> }
              </select>
            </td>
          </tr>
        }
      </tbody>
    </table>
  `,
})
export class Users {
  private api = inject(Api);
  readonly auth = inject(Auth);
  readonly users = signal<User[]>([]);
  readonly roles: Role[] = ['Requester', 'Agent', 'Admin'];
  constructor() { this.load(); }
  load() { this.api.users().subscribe((u) => this.users.set(u)); }
  setRole(u: User, role: Role) { this.api.setRole(u.id, role).subscribe(() => this.load()); }
}
