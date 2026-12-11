export type Role = 'Requester' | 'Agent' | 'Admin';
export type Priority = 'Low' | 'Normal' | 'High' | 'Urgent';
export type TicketStatus = 'Open' | 'InProgress' | 'WaitingOnCustomer' | 'Resolved' | 'Closed';
export type SlaState = 'OnTrack' | 'AtRisk' | 'Breached' | 'Met' | 'Paused';

export interface User { id: number; name: string; email: string; role: Role; isDemo: boolean }
export interface Person { id: number; name: string }
export interface Sla { firstResponse: SlaState; resolution: SlaState; firstResponseDueAt: string; resolutionDueAt: string }

export interface TicketSummary {
  id: number; title: string; priority: Priority; status: TicketStatus;
  requester: Person; assignee: Person | null; createdAt: string; updatedAt: string; sla: Sla;
}
export interface Comment { id: number; author: Person; body: string; isInternal: boolean; createdAt: string }
export interface AuditEntry { id: number; actor: Person; action: string; field: string | null; oldValue: string | null; newValue: string | null; at: string }
export interface TicketDetail { ticket: TicketSummary; description: string; comments: Comment[]; audit: AuditEntry[] | null }

export interface Dashboard {
  open: number; unassigned: number; atRisk: number; breached: number; resolvedLast7Days: number;
  medianFirstResponseMinutes: number | null; slaMetPercentLast30Days: number; openByPriority: Record<Priority, number>;
}

export const PRIORITIES: Priority[] = ['Urgent', 'High', 'Normal', 'Low'];
export const STATUSES: TicketStatus[] = ['Open', 'InProgress', 'WaitingOnCustomer', 'Resolved', 'Closed'];
export const STATUS_LABEL: Record<TicketStatus, string> = {
  Open: 'Open', InProgress: 'In progress', WaitingOnCustomer: 'Waiting on customer', Resolved: 'Resolved', Closed: 'Closed',
};
