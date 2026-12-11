import { Component, computed, input } from '@angular/core';
import { Sla, TicketStatus } from './types';
import { relative } from './format';

/** Shows the SLA target that matters most right now. */
@Component({
  selector: 'app-sla-badge',
  template: `<span class="badge" [class]="'badge sla-' + view().state.toLowerCase()" [title]="view().title">{{ view().label }}</span>`,
})
export class SlaBadge {
  readonly sla = input.required<Sla>();
  readonly status = input.required<TicketStatus>();

  readonly view = computed(() => {
    const s = this.sla();
    const done = this.status() === 'Resolved' || this.status() === 'Closed';
    // Before the first reply, the first-response clock is the one to watch.
    const useFirst = !done && s.firstResponse !== 'Met' && s.firstResponse !== 'Breached';
    const state = useFirst ? s.firstResponse : s.resolution;
    const due = useFirst ? s.firstResponseDueAt : s.resolutionDueAt;
    const what = useFirst ? 'response' : 'resolution';
    const label =
      state === 'Breached' ? `${what} overdue` :
      state === 'Met' ? 'SLA met' :
      state === 'Paused' ? 'SLA paused' :
      `${what} ${relative(due)}`;
    return { state, label, title: `First response: ${s.firstResponse} · Resolution: ${s.resolution}` };
  });
}
