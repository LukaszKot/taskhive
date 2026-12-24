# ADR-0014: Aggregates raise domain events, an event processor per aggregate publishes them

**Date**: 2026-12-24
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-116

## Context

ADR-0013 has a producer add `OutboxMessage.Create(event, publishAt)` to its own context next to the change. In PA-116 that put the departure events into `LeaveSpaceHandler` and `RemoveMemberHandler`. A command handler then decides what happened to the aggregate, and any new caller of `Space.Leave` can forget the event.

Two rules limit where publishing can live:

- Domain depends only on SharedKernel.
- Integration events live in the producing module's Contracts (ADR-0013), so Domain can't create them.

## Decision

This changes how a producer writes to the outbox. The rest of ADR-0013 stands.

- **The aggregate raises.** An aggregate that publishes events extends `AggregateRoot` (SharedKernel) and calls `Raise` where the change happens, only when it succeeds. Domain events are records in the module's `Domain/Events`, implement `IDomainEvent` and use the domain's own types.
- **An event processor per aggregate publishes.** The module's Application implements `IDomainEventProcessor<TAggregate>` in `Events/`. It turns a domain event into the integration events other modules see, or into none. `SpaceEventProcessor` is the first.
- **The save runs it.** The module registers it with `options.UseDomainEventProcessor<TAggregate>(provider)` on its DbContext. Before each save, an interceptor passes the events of the tracked aggregates to the processor, adds the outbox rows to the same context and clears the events. The rows commit with the change or not at all.
- **Handlers only call the aggregate.** They don't create outbox messages.

`PublishAt` is the time of the save.

## Alternatives Considered

### Handlers add the outbox message (ADR-0013 as written)
- **Pros**: No new types.
- **Cons**: Every handler that calls the aggregate must remember the event.
- **Why not**: The aggregate knows what happened to it.

### The event processor in the Domain project
- **Pros**: The aggregate and its processor sit together.
- **Cons**: Domain would have to reference Contracts, or integration events would have to move into Domain, where other modules may not reach them.
- **Why not**: It breaks the module boundaries that the architecture tests check.

### One mapper per module, as in Tempo
- **Pros**: One registration per module.
- **Cons**: One class grows with every aggregate of the module.
- **Why not**: A processor per aggregate stays next to what it describes.

## Consequences

### Positive
- An event can't be forgotten by a new caller of the aggregate.
- Domain events are unit tested on the aggregate, without a database.

### Negative
- Each published event has two records, one in Domain and one in Contracts.
- An aggregate whose processor isn't registered raises events that go nowhere.

### Risks
- A change made with `ExecuteDelete` or `ExecuteUpdate` raises nothing. `SpaceRemoval` (PA-497) still needs its own way to publish.
- Work scheduled for later (PA-149) needs its own `PublishAt`, which the processor doesn't support yet.
