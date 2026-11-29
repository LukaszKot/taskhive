# ADR-0001: Modular monolith with a single Api host

**Date**: 2026-11-29
**Status**: proposed
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-102

## Context

TaskHive covers several areas with their own rules: spaces and membership, tasks and projects, habits with statistics, AI agents, and notifications. Keeping them in one Domain/Application/Infrastructure set would let them tangle over time. The spec also first named two .NET deployables, an API and Jobs. Both would be container apps, and the API scales to zero to keep cost near nothing. A Jobs app with its own timers would either scale to zero as well, so its timers never fire, or run all the time and cost money.

## Decision

The backend is a **modular monolith**. Each module lives in `src/Modules/<Module>/` as four projects, `TaskHive.<Module>.Domain`, `.Application`, `.Infrastructure` and `.Contracts`. Shared base types live in `src/BuildingBlocks/TaskHive.SharedKernel`.

Planned modules:

| Module | Covers |
| --- | --- |
| Spaces | Accounts, spaces, members, invitations, roles |
| Work | Projects, sections, tasks, tags, templates, comments, reminders |
| Habits | Habits, logs, statuses, statistics |
| Agents | AI agents, their connections and project grants |
| Notifications | Activity, push and email delivery |

Each module is created by the first ticket that needs it, following the Habits example. Boundaries are enforced by `tests/TaskHive.Architecture.Tests`:

- Domain depends only on SharedKernel.
- Application does not depend on Infrastructure.
- A module reaches another module only through that module's `Contracts`.
- SharedKernel depends on no module.

There is **one host**, `src/Hosts/TaskHive.Api`, and no separate Jobs app. Work due later is written to an outbox table with a publish-at time, then published to Azure Service Bus and consumed by the Api itself. The container app scales on HTTP traffic and queue length. While it is at zero, due messages wait until the next start, which is accepted. The outbox and Service Bus details get their own ADR in the ticket that builds them.

The image is `ghcr.io/lukaszkot/taskhive-api`, tagged `sha-<short>` on every merge to `main` and `latest` for the newest one.

## Alternatives Considered

### Alternative 1: One Domain/Application/Infrastructure set with module folders
- **Pros**: Fewer projects; simpler solution.
- **Cons**: Boundaries are only namespaces, so nothing in the build stops a module reaching into another's internals.
- **Why not**: Several domains are planned, and project references make the boundaries visible and enforceable.

### Alternative 2: Separate Jobs app (long-running or Container Apps Job on a cron)
- **Pros**: Background work is isolated from request handling; a cron job costs nothing between runs.
- **Cons**: A second image and deployment. A long-running worker can't scale to zero. A cron job needs a trigger per kind of work and still runs on a fixed schedule.
- **Why not**: The outbox and Service Bus let the Api do the same work, waking only when there are messages.

## Consequences

### Positive
- Modules can be moved out into their own services later, because they already talk only through `Contracts`.
- One image, one container app, one deployment pipeline.

### Negative
- More projects per module (four) than a layered single set.
- Background work shares the Api process, so a heavy job competes with requests.

### Risks
- A reminder due while the Api is scaled to zero is delivered late, at the next start. This is accepted. Service Bus scheduled messages could wake the Api on time; the outbox ticket checks whether the chosen tier supports them.
- The architecture tests only see projects the test project references. Each new module's Infrastructure project must be added to `TaskHive.Architecture.Tests.csproj`.
