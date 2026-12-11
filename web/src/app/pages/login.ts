import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Auth } from '../shared/auth';
import { Role } from '../shared/types';

@Component({
  selector: 'app-login',
  imports: [FormsModule],
  template: `
    <section class="login">
      <h1>Helpdesk</h1>
      <p class="muted">A ticketing system for support teams: queues, SLA timers, internal notes and a full audit log.</p>

      <h2>Try the demo</h2>
      <p class="muted small">Sign in as any role with one click. Demo data resets every 6 hours.</p>
      <div class="demo-buttons">
        @for (r of roles; track r.role) {
          <button type="button" (click)="demo(r.role)" [disabled]="busy()">
            <strong>{{ r.role }}</strong><span class="small muted">{{ r.blurb }}</span>
          </button>
        }
      </div>

      <details>
        <summary class="small muted">Sign in with email</summary>
        <form (ngSubmit)="login()" class="stack">
          <label>Email <input name="email" type="email" [(ngModel)]="email" required autocomplete="username" /></label>
          <label>Password <input name="password" type="password" [(ngModel)]="password" required autocomplete="current-password" /></label>
          <button type="submit" class="primary" [disabled]="busy()">Sign in</button>
        </form>
      </details>
      @if (error()) { <p class="error">{{ error() }}</p> }
    </section>
  `,
})
export class Login {
  private auth = inject(Auth);
  private router = inject(Router);
  readonly busy = signal(false);
  readonly error = signal('');
  email = '';
  password = '';

  readonly roles: { role: Role; blurb: string }[] = [
    { role: 'Requester', blurb: 'Raise tickets and reply' },
    { role: 'Agent', blurb: 'Work the queues' },
    { role: 'Admin', blurb: 'Everything, plus user roles' },
  ];

  async demo(role: Role) { await this.run(() => this.auth.demo(role)); }
  async login() { await this.run(() => this.auth.login(this.email, this.password)); }

  private async run(fn: () => Promise<void>) {
    this.busy.set(true);
    this.error.set('');
    try {
      await fn();
      await this.router.navigateByUrl(this.auth.isStaff() ? '/dashboard' : '/tickets');
    } catch (e: any) {
      this.error.set(e?.status === 429 ? 'Too many attempts. Try again in a minute.' : e?.error?.detail ?? 'Sign-in failed.');
    } finally {
      this.busy.set(false);
    }
  }
}
