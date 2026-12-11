import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../shared/api';
import { Auth } from '../shared/auth';
import { SlaBadge } from '../shared/sla-badge';
import { STATUS_LABEL, TicketSummary } from '../shared/types';
import { relative } from '../shared/format';

@Component({
  selector: 'app-tickets',
  imports: [RouterLink, SlaBadge, FormsModule],
  template: `
    <div class="tickets-layout">
      <nav class="queues">
        @for (q of queues(); track q.id) {
          <a [routerLink]="[]" [queryParams]="{ queue: q.id }" [class.active]="activeQueue() === q.id">{{ q.label }}</a>
        }
      </nav>
      <section>
        <div class="toolbar">
          <h1>{{ title() }}</h1>
          <input type="search" placeholder="Search or #id" [(ngModel)]="search" (keyup.enter)="load()" />
          <a routerLink="/tickets/new" class="button primary">New ticket</a>
        </div>
        @if (loading()) { <p class="muted">Loading…</p> }
        @else if (tickets().length === 0) { <p class="muted empty">Nothing in this queue.</p> }
        @else {
          <table class="ticket-table">
            <thead><tr><th>#</th><th>Title</th><th>Priority</th><th>Status</th><th>Assignee</th><th>SLA</th><th>Updated</th></tr></thead>
            <tbody>
              @for (t of tickets(); track t.id) {
                <tr (click)="open(t)" tabindex="0" (keyup.enter)="open(t)">
                  <td class="muted mono">{{ t.id }}</td>
                  <td><span class="title">{{ t.title }}</span><span class="small muted block">{{ t.requester.name }}</span></td>
                  <td><span class="prio prio-{{ t.priority.toLowerCase() }}">{{ t.priority }}</span></td>
                  <td>{{ statusLabel[t.status] }}</td>
                  <td>{{ t.assignee?.name ?? '—' }}</td>
                  <td><app-sla-badge [sla]="t.sla" [status]="t.status" /></td>
                  <td class="muted small">{{ rel(t.updatedAt) }}</td>
                </tr>
              }
            </tbody>
          </table>
        }
      </section>
    </div>
  `,
})
export class Tickets {
  private api = inject(Api);
  private auth = inject(Auth);
  private router = inject(Router);

  readonly queue = input<string>(); // bound from ?queue=
  readonly tickets = signal<TicketSummary[]>([]);
  readonly loading = signal(true);
  readonly statusLabel = STATUS_LABEL;
  readonly rel = relative;
  search = '';

  readonly queues = computed(() =>
    this.auth.isStaff()
      ? [
          { id: 'mine', label: 'Assigned to me' },
          { id: 'unassigned', label: 'Unassigned' },
          { id: 'open', label: 'All open' },
          { id: 'at-risk', label: 'At risk' },
          { id: 'breached', label: 'Breached' },
          { id: 'closed', label: 'Resolved & closed' },
        ]
      : [
          { id: 'open', label: 'My open tickets' },
          { id: 'closed', label: 'Resolved & closed' },
        ],
  );
  readonly activeQueue = computed(() => this.queue() ?? (this.auth.isStaff() ? 'mine' : 'open'));
  readonly title = computed(() => this.queues().find((q) => q.id === this.activeQueue())?.label ?? 'Tickets');

  constructor() {
    effect(() => {
      this.activeQueue();
      this.load();
    });
  }

  load() {
    this.loading.set(true);
    this.api.tickets(this.activeQueue(), this.search).subscribe((t) => {
      this.tickets.set(t);
      this.loading.set(false);
    });
  }

  open(t: TicketSummary) { this.router.navigate(['/tickets', t.id]); }
}
