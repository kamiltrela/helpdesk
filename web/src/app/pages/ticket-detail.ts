import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api } from '../shared/api';
import { Auth } from '../shared/auth';
import { SlaBadge } from '../shared/sla-badge';
import { PRIORITIES, Priority, STATUSES, STATUS_LABEL, TicketDetail as Detail, TicketStatus, User } from '../shared/types';
import { relative } from '../shared/format';

@Component({
  selector: 'app-ticket-detail',
  imports: [FormsModule, RouterLink, SlaBadge],
  template: `
    <a routerLink="/tickets" class="muted small">← Tickets</a>
    @if (detail(); as d) {
      <div class="detail-layout">
        <article>
          <p class="muted mono small">#{{ d.ticket.id }} · opened by {{ d.ticket.requester.name }} {{ rel(d.ticket.createdAt) }}</p>
          <h1>{{ d.ticket.title }}</h1>
          <p class="description">{{ d.description }}</p>

          <div class="tabs">
            <button type="button" [class.active]="tab() === 'conversation'" (click)="tab.set('conversation')">Conversation ({{ d.comments.length }})</button>
            @if (d.audit) {
              <button type="button" [class.active]="tab() === 'audit'" (click)="tab.set('audit')">Audit log ({{ d.audit.length }})</button>
            }
          </div>

          @if (tab() === 'conversation') {
            <ol class="comments">
              @for (c of d.comments; track c.id) {
                <li [class.internal]="c.isInternal">
                  <div class="small"><strong>{{ c.author.name }}</strong>
                    <span class="muted"> · {{ rel(c.createdAt) }}</span>
                    @if (c.isInternal) { <span class="badge internal-badge">Internal note</span> }
                  </div>
                  <p>{{ c.body }}</p>
                </li>
              } @empty { <li class="muted small">No replies yet.</li> }
            </ol>
            @if (canReply()) {
              <form (ngSubmit)="reply()" class="stack reply">
                <textarea name="body" rows="4" [(ngModel)]="body" [placeholder]="internal ? 'Internal note, visible to staff only' : 'Write a reply'"></textarea>
                <div class="row">
                  @if (auth.isStaff()) {
                    <label class="small inline"><input type="checkbox" name="internal" [(ngModel)]="internal" /> Internal note</label>
                  }
                  <button class="primary" type="submit" [disabled]="!body.trim() || busy()">{{ internal ? 'Add note' : 'Send reply' }}</button>
                </div>
              </form>
            }
          } @else if (d.audit) {
            <ol class="audit">
              @for (a of d.audit; track a.id) {
                <li class="small">
                  <span class="mono muted">{{ a.at.slice(0, 16).replace('T', ' ') }}</span>
                  <strong>{{ a.actor.name }}</strong> {{ a.action }}
                  @if (a.field) { <span class="muted">{{ a.oldValue ?? '—' }} → {{ a.newValue ?? '—' }}</span> }
                  @else if (a.newValue) { <span class="muted">({{ a.newValue }})</span> }
                </li>
              }
            </ol>
          }
        </article>

        <aside class="panel">
          <dl>
            <dt>SLA</dt>
            <dd><app-sla-badge [sla]="d.ticket.sla" [status]="d.ticket.status" />
              <div class="small muted">{{ slaLine('First response', d.ticket.sla.firstResponse, d.ticket.sla.firstResponseDueAt) }}</div>
              <div class="small muted">{{ slaLine('Resolution', d.ticket.sla.resolution, d.ticket.sla.resolutionDueAt) }}</div>
            </dd>

            <dt>Status</dt>
            <dd>
              @if (auth.isStaff()) {
                <select [ngModel]="d.ticket.status" (ngModelChange)="update({ status: $event })">
                  @for (s of statuses; track s) { <option [value]="s">{{ statusLabel[s] }}</option> }
                </select>
              } @else {
                {{ statusLabel[d.ticket.status] }}
                @if (d.ticket.status === 'Resolved') { <button type="button" class="link" (click)="update({ status: 'Open' })">Reopen</button> }
                @if (d.ticket.status !== 'Closed') { <button type="button" class="link" (click)="update({ status: 'Closed' })">Close</button> }
              }
            </dd>

            <dt>Priority</dt>
            <dd>
              @if (auth.isStaff()) {
                <select [ngModel]="d.ticket.priority" (ngModelChange)="update({ priority: $event })">
                  @for (p of priorities; track p) { <option [value]="p">{{ p }}</option> }
                </select>
              } @else { {{ d.ticket.priority }} }
            </dd>

            <dt>Assignee</dt>
            <dd>
              @if (auth.isStaff()) {
                <select [ngModel]="d.ticket.assignee?.id ?? 0" (ngModelChange)="assign(+$event)">
                  <option [value]="0">Unassigned</option>
                  @for (u of staff(); track u.id) { <option [value]="u.id">{{ u.name }}</option> }
                </select>
                @if (d.ticket.assignee?.id !== auth.user()?.id) {
                  <button type="button" class="link" (click)="assign(auth.user()!.id)">Assign to me</button>
                }
              } @else { {{ d.ticket.assignee?.name ?? 'Not yet assigned' }} }
            </dd>
          </dl>
          @if (error()) { <p class="error small">{{ error() }}</p> }
        </aside>
      </div>
    } @else { <p class="muted">Loading…</p> }
  `,
})
export class TicketDetail {
  private api = inject(Api);
  readonly auth = inject(Auth);
  readonly id = input.required<string>();
  readonly detail = signal<Detail | null>(null);
  readonly staff = signal<User[]>([]);
  readonly tab = signal<'conversation' | 'audit'>('conversation');
  readonly busy = signal(false);
  readonly error = signal('');
  readonly statuses = STATUSES;
  readonly priorities = PRIORITIES;
  readonly statusLabel = STATUS_LABEL;
  readonly rel = relative;
  readonly canReply = computed(() => this.detail()?.ticket.status !== 'Closed' || this.auth.isStaff());
  body = '';
  internal = false;

  constructor() {
    effect(() => this.load(+this.id()));
    if (this.auth.isStaff()) this.api.users().subscribe((u) => this.staff.set(u));
  }

  load(id: number) { this.api.ticket(id).subscribe((d) => this.detail.set(d)); }

  update(changes: { status?: TicketStatus; priority?: Priority; assigneeId?: number; unassign?: boolean }) {
    this.error.set('');
    this.api.updateTicket(+this.id(), changes).subscribe({
      next: () => this.load(+this.id()),
      error: (e) => this.error.set(e?.error?.detail ?? 'Update failed.'),
    });
  }

  slaLine(what: string, state: string, due: string) {
    switch (state) {
      case 'Met': return `${what}: met`;
      case 'Breached': return `${what}: overdue (was due ${relative(due)})`;
      case 'Paused': return `${what}: paused while waiting on customer`;
      default: return `${what} due ${relative(due)}`;
    }
  }

  assign(userId: number) { this.update(userId ? { assigneeId: userId } : { unassign: true }); }

  reply() {
    this.busy.set(true);
    this.api.comment(+this.id(), this.body, this.internal).subscribe({
      next: () => { this.body = ''; this.internal = false; this.busy.set(false); this.load(+this.id()); },
      error: () => { this.error.set('Could not send.'); this.busy.set(false); },
    });
  }
}
