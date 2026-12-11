import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../shared/api';
import { Dashboard as D, PRIORITIES } from '../shared/types';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink],
  template: `
    <h1>Dashboard</h1>
    @if (d(); as d) {
      <div class="stats">
        <a class="stat" [routerLink]="['/tickets']" [queryParams]="{ queue: 'open' }"><span>{{ d.open }}</span>Open</a>
        <a class="stat" [routerLink]="['/tickets']" [queryParams]="{ queue: 'unassigned' }"><span>{{ d.unassigned }}</span>Unassigned</a>
        <a class="stat warn" [routerLink]="['/tickets']" [queryParams]="{ queue: 'at-risk' }"><span>{{ d.atRisk }}</span>At risk</a>
        <a class="stat bad" [routerLink]="['/tickets']" [queryParams]="{ queue: 'breached' }"><span>{{ d.breached }}</span>Breached</a>
      </div>
      <div class="stats secondary">
        <div class="stat"><span>{{ d.resolvedLast7Days }}</span>Resolved, last 7 days</div>
        <div class="stat"><span>{{ fmtMinutes(d.medianFirstResponseMinutes) }}</span>Median first response</div>
        <div class="stat"><span>{{ d.slaMetPercentLast30Days }}%</span>Resolution SLA met, 30 days</div>
      </div>
      <h2>Open by priority</h2>
      <div class="bars">
        @for (p of priorities; track p) {
          <div class="bar-row">
            <span class="prio prio-{{ p.toLowerCase() }}">{{ p }}</span>
            <div class="bar"><div [style.width.%]="pct(d.openByPriority[p], d.open)"></div></div>
            <span class="mono small">{{ d.openByPriority[p] }}</span>
          </div>
        }
      </div>
    } @else { <p class="muted">Loading…</p> }
  `,
})
export class Dashboard {
  readonly d = signal<D | null>(null);
  readonly priorities = PRIORITIES;
  constructor() { inject(Api).dashboard().subscribe((d) => this.d.set(d)); }
  pct(n: number, total: number) { return total ? (100 * n) / total : 0; }
  fmtMinutes(m: number | null) {
    if (m === null) return '—';
    return m < 60 ? `${Math.round(m)}m` : `${Math.floor(m / 60)}h ${Math.round(m % 60)}m`;
  }
}
