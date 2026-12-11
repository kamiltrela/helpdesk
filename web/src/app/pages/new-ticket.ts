import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../shared/api';
import { PRIORITIES, Priority } from '../shared/types';

@Component({
  selector: 'app-new-ticket',
  imports: [FormsModule, RouterLink],
  template: `
    <a routerLink="/tickets" class="muted small">← Tickets</a>
    <h1>New ticket</h1>
    <form (ngSubmit)="submit()" class="stack narrow">
      <label>Title <input name="title" [(ngModel)]="title" maxlength="200" required /></label>
      <label>What's happening?
        <textarea name="description" rows="8" [(ngModel)]="description" required
          placeholder="What did you expect, what happened instead, and how often?"></textarea>
      </label>
      <label>Priority
        <select name="priority" [(ngModel)]="priority">
          @for (p of priorities; track p) { <option [value]="p">{{ p }}</option> }
        </select>
      </label>
      @if (error()) { <p class="error">{{ error() }}</p> }
      <button class="primary" type="submit" [disabled]="busy()">Submit ticket</button>
    </form>
  `,
})
export class NewTicket {
  private api = inject(Api);
  private router = inject(Router);
  readonly priorities = PRIORITIES;
  readonly busy = signal(false);
  readonly error = signal('');
  title = '';
  description = '';
  priority: Priority = 'Normal';

  submit() {
    this.busy.set(true);
    this.api.createTicket(this.title, this.description, this.priority).subscribe({
      next: (t) => this.router.navigate(['/tickets', t.id]),
      error: (e) => {
        const errs = e?.error?.errors as Record<string, string[]> | undefined;
        this.error.set(errs ? Object.values(errs).flat().join(' ') : 'Could not create the ticket.');
        this.busy.set(false);
      },
    });
  }
}
