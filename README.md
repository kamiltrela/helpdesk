# Helpdesk

[![Deploy](https://github.com/kamiltrela/helpdesk/actions/workflows/deploy.yml/badge.svg)](https://github.com/kamiltrela/helpdesk/actions/workflows/deploy.yml)

Live demo at **[helpdesk.kamiltrela.com](https://helpdesk.kamiltrela.com)**. Click a role on the sign-in page; no account needed.

A ticketing system for a support team, built around three questions: what's urgent, who owns it, and is it about to breach its SLA? I worked as an AppOps technician on Zendesk, Intercom and Jira for three and a half years, so this is the tool I'd want on the other side of the desk.

![tickets](docs/tickets.png)

## Features

- **Queues:** assigned to me, unassigned, all open, at risk, breached, resolved. Sorted most urgent first.
- **SLA timers per priority.** Each priority has first-response and resolution targets (Urgent 1h/4h, High 4h/24h, Normal 8h/3d, Low 24h/5d). A target is *at risk* when less than 25% of its window remains.
- **The clock pauses while waiting on the customer.** When the requester replies, the ticket goes back to In progress and the deadline moves out by the time spent waiting.
- **Roles:** requesters see only their own tickets; agents work every queue and can leave internal notes that requesters never see; admins also manage user roles.
- **Audit log.** Every change (status, priority, assignee, replies, notes) is recorded with who made it and when, in the same transaction as the change.
- **Dashboard:** open, unassigned, at-risk and breached counts, median first response time, and SLA attainment.
- **One-click demo logins** for each role. In demo mode the data resets every 6 hours.

![ticket](docs/ticket.png)

## Stack

| | |
|---|---|
| API | ASP.NET Core 10 minimal APIs, C# |
| Data | EF Core 10 + SQLite, code-first migrations |
| Auth | Cookie authentication, role-based policies, rate-limited login |
| Front end | Angular 22 (standalone components, signals, lazy routes) |
| Tests | xUnit: SLA rules as unit tests, plus API tests through `WebApplicationFactory` with a fake clock |
| Ops | Single Docker image (Angular served by the API), JSON logs, `/api/health`, GitHub Actions to GHCR to VPS |

## Design notes

- **SLA logic is pure.** `Domain/SlaPolicy.cs` takes "now" as an argument and does no I/O, so pausing, reprioritising and breaching are all tested directly.
- **All mutations go through `TicketService`**, so SLA side effects and audit entries can't be forgotten by an endpoint.
- **Permissions are enforced on the server.** The UI hides what you can't do, but the API checks every request: a requester asking for someone else's ticket gets a 404, not a 403, so ticket IDs can't be probed.
- **SQLite fits.** One small team, one server: a file in a Docker volume, with nothing extra to run or patch. EF Core keeps the option to move to Postgres open.

## Run locally

```bash
# API on :5080 (creates data/helpdesk.db and seeds demo data)
cd api/Helpdesk.Api
ASPNETCORE_URLS=http://127.0.0.1:5080 dotnet run

# Angular dev server on :4200, proxying /api to :5080
cd web && npm install && npx ng serve

# Tests
cd api && dotnet test
cd web && npx ng test --watch=false
```

## Deploy

Pushing to `main` runs the API and web tests, builds one image, pushes it to GHCR, and deploys it to `/opt/apps/helpdesk` on the VPS (once `DEPLOY_ENABLED` is `true`). Caddy serves it at `helpdesk.kamiltrela.com`. See [vps-infrastructure](https://github.com/kamiltrela/vps-infrastructure).

## Part of kamiltrela.com

Every project runs on one self-managed VPS. The others:

- **Portfolio**: [kamiltrela.com](https://kamiltrela.com) · [source](https://github.com/kamiltrela/portfolio)
- **Uptime monitor**: [status.kamiltrela.com](https://status.kamiltrela.com) · [source](https://github.com/kamiltrela/uptime-monitor)
- **Log explorer**: [logs.kamiltrela.com](https://logs.kamiltrela.com) · [source](https://github.com/kamiltrela/log-explorer)
- **Infrastructure and Grafana**: [grafana.kamiltrela.com](https://grafana.kamiltrela.com) · [source](https://github.com/kamiltrela/vps-infrastructure)
