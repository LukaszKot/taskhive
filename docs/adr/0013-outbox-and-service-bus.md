# ADR-0013: Outbox with publish-at, Service Bus publisher and consumer in the API

**Date**: 2026-12-21
**Status**: proposed
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-257

## Context

ADR-0001 sends background work through an outbox with a publish-at time to Azure Service Bus, consumed by the API itself, and leaves the details to this ticket. The spec (Architecture decisions, Background work) accepts that work due while the API is scaled to zero arrives late.

PA-256 created the namespace `sbns-taskhive` on the **Basic** tier with Entra authentication only, the queue `background-work`, Data Sender and Data Receiver roles for `id-taskhive-api`, and a KEDA scale rule on the queue length. The API gets `ServiceBus__FullyQualifiedNamespace` and `ServiceBus__QueueName`.

Constraints:

- ADR-0007 rules out a transaction across module DbContexts, and `UnitOfWorkBehavior` saves each module's context separately (ADR-0008).
- Basic has no duplicate detection and no transactions, so a send and a database write can't be made atomic.
- Basic caps a message's time-to-live at 14 days. For a scheduled message, the time-to-live counts from the scheduled enqueue time, not from the send.
- The first producers and consumers are space departures (ADR-0010, ADR-0012), then due evaluation (PA-149) and the tombstone purge (ADR-0009).

## Decision

### Outbox table in each module's schema

`SpaceScopedDbContext` maps `OutboxMessage` into every module context, so each module has its own `<schema>.OutboxMessages` table:

| Column | Meaning |
| --- | --- |
| `Id` | UUIDv7, also the Service Bus `MessageId` |
| `Type` | the event's name, the Service Bus `Subject` |
| `Payload` | the event as JSON |
| `PublishAt` | when the work is due |
| `SentAt` | when the publisher handed it to Service Bus, null until then |

A filtered index on `PublishAt` where `SentAt` is null serves the publisher.

A producer adds `OutboxMessage.Create(event, publishAt)` to its own context next to the change. The command's single `SaveChanges` writes both in one transaction. A change made with `ExecuteDelete` or `ExecuteUpdate` runs outside that save, so a change that needs an event must go through tracked entities or an explicit transaction. `SpaceRemoval` (PA-497) is the first case.

Event records implement `IIntegrationEvent` and live in the producing module's Contracts. Their name is the record's type name, which must be unique and must not change while messages are in flight.

### Publishing: every message at once, scheduled in Service Bus

`OutboxPublisher`, a hosted service in the API, sweeps every module's outbox at startup and then every five seconds. It sends each unsent row straight away. If `PublishAt` is in the future, it sets `ScheduledEnqueueTime = PublishAt`. After each send it sets `SentAt`.

Service Bus holds a scheduled message until it's due. When the message becomes active, the queue length rises and the KEDA rule starts the API, so due work wakes the API on time even from zero replicas. Basic supports scheduled messages, and because the time-to-live starts at the enqueue time, work can be scheduled more than 14 days ahead.

A crash between the send and setting `SentAt` sends the message again on the next sweep. A message that fails to send, or a module outbox that can't be read, is logged and retried on the next sweep without holding back the other messages or modules. Sent rows are kept; purging them is a follow-up.

### Consuming: one processor, dispatch through the module's Contracts

A `ServiceBusProcessor` in the API receives with peek-lock, one message at a time, and settles messages itself:

- It looks up the message's `Subject` in a registry of events. A module registers each event it consumes with `AddIntegrationEventHandler<TEvent, THandler>()`, so types are never resolved by name through reflection.
- It deserializes the body and calls every `IIntegrationEventHandler<TEvent>` in a new DI scope.
- Success completes the message. An exception abandons it, Service Bus redelivers it, and after the queue's maximum delivery count it moves to the dead-letter queue. An unknown `Subject` is dead-lettered at once.

Handlers live in the consuming module's Application. They usually send a Mediator command, so `UnitOfWorkBehavior` saves. They enter their own `SpaceContext`.

### Delivery guarantees

- **At least once.** A message can arrive twice: after a crash between send and mark, after a lock expires, or after a redelivery. Every handler must be idempotent, which it usually is by checking the current state.
- **No claiming of rows.** The publisher assumes it runs once. Two publishers running together both send every unsent row. That happens briefly while a deploy overlaps the old and new revision, and on every sweep once PA-105 allows more than one replica. Idempotent handlers make this safe, but if duplicates get noisy, rows have to be claimed (for example with `UPDLOCK, READPAST`) first.
- **No ordering.** Messages may arrive in any order.
- **No cancellation.** When the work behind a scheduled message changes or disappears, the message still arrives. The handler re-reads the current state and does nothing if the work no longer applies.

### Behaviour while the API is scaled to zero

- A scheduled message that becomes due while the API is at zero activates in the queue. KEDA notices within its polling interval (30 seconds by default) and starts a replica. The work runs after the cold start, plus the database resume if SQL serverless has paused. That is typically under a minute or two late.
- An outbox row written just before the API stops, and not yet swept, is published at the next start, triggered by HTTP or by the queue. That can be much later. It's unlikely, because the API stays up for the scale-down cool-down after the request that wrote the row, and the publisher sweeps every five seconds.
- Late delivery is accepted, as the spec says.

### Configuration

- The publisher and the processor run only when `ServiceBus:FullyQualifiedNamespace` is set. Local runs and the integration-test API container run without Service Bus.
- The API authenticates with its user-assigned identity, whose client ID comes from `AZURE_CLIENT_ID`. Terraform sets it on the container app.

## Alternatives Considered

### 1. One shared outbox table

- **Pros**: the publisher reads one table.
- **Cons**: every module maps a table that one module owns, and migrations must exclude it everywhere else.
- **Why not**: a table per module keeps each module the owner of its schema, and atomicity comes for free from the existing save.

### 2. Keep rows in SQL until they're due

- **Pros**: changed work can be cancelled by deleting the row, and nothing sits in Service Bus for long.
- **Cons**: something has to be running to publish a row when it falls due. At zero replicas nothing is, so a reminder would wait for the next request.
- **Why not**: it defeats the queue scale rule, which is what lets the API wake on time.

### 3. Cancel scheduled messages when work changes

- **Pros**: fewer stale messages.
- **Cons**: needs the sequence number stored per message. Cancellation races with activation (the docs warn about this), so handlers must re-check state anyway.
- **Why not**: re-checking state in the handler is needed regardless and is enough.

### 4. Send the message from the request, after commit

- **Pros**: no polling.
- **Cons**: a crash or failure after commit loses the message, which is exactly what the outbox prevents.
- **Why not**: the ticket requires that no message is ever lost.

## Consequences

### Positive

- No transaction across modules. Each module's change and its message commit together.
- Due work wakes the API from zero on time, without a separate worker.
- Consumers depend only on the producing module's Contracts.

### Negative

- Every handler must be idempotent and tolerate stale or reordered messages.
- Sent outbox rows accumulate until a purge exists.
- While the API runs, the publisher queries each module's outbox every five seconds.

### Risks

- A handler that keeps failing fills the dead-letter queue unnoticed. Alerting on dead-lettered messages isn't part of this ticket.
- Renaming an event record strands its messages already in flight, which are then dead-lettered.
- A message that can never be sent, such as a payload over Basic's 256 KB limit, is retried and logged on every sweep and never reaches Service Bus. Events should carry IDs, not content.
- Basic's support for scheduled messages is confirmed against the real namespace after deployment.
