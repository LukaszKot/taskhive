# ADR-0009: Sync engine: stamps as sortable strings, clocks in one JSON column, idempotent push without a mutation log

**Date**: 2026-12-14
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-109

## Context

ADR-0003 settles the sync protocol: pull and push, last write wins per field by HLC stamp, tombstones, and a delete that always wins. It leaves several details to PA-109:

- how a stamp is written on the wire;
- whether the clocks per field sit in companion columns or in one JSON column;
- how far ahead of the server a client stamp may be before it's clamped;
- how a retried push is kept from being applied twice;
- how the protocol version travels.

PA-109 also comes before any synced entity. There is no Work module yet, and Habits has no domain. Projects (PA-116), habits (PA-138) and tasks are all built later, and each of them must be able to plug its tables into sync without changing the engine.

## Decision

### A generic engine in a building block

- Sync lives in **`src/BuildingBlocks/TaskHive.Sync`**, not in a module. It has no tables of its own. Each module's Infrastructure registers its synced entities with `AddSyncTable<TContext, TEntity>(...)`, which a module could not do if sync were another module (ADR-0001: modules reach each other only through Contracts).
- A **sync table** describes one entity: its name on the wire, its DbContext, its ID, a factory for a row created by a client, and per field a getter and a setter of JSON values. Only described fields can be pushed.
- The Mediator messages `PullChangesQuery` and `PushChangesCommand` and their handlers live in the same building block, and the host adds it to Mediator's assemblies. This departs from ADR-0008, which puts messages in a module's Contracts, because sync's API belongs to no module.
- The types a domain entity needs (`Hlc`, `FieldClocks`, `ISynced`) live in SharedKernel, under `Sync/`, so Domain projects still depend only on SharedKernel.

### Stamps

- An HLC stamp is a string: **`{milliseconds:D15}:{counter:D5}:{nodeId}`**, for example `001765708800000:00000:9f3c…`. Milliseconds are Unix time.
- Comparing two stamps as plain strings (ordinal) gives ADR-0003's order: milliseconds, then counter, then node ID. Clients compare and store them without parsing.
- A stamp that doesn't match the format is rejected.

### What a synced row stores

Every entity that implements `ISynced` gets, by convention in `SpaceScopedDbContext`:

- `ChangeSeq`: a `rowversion` shadow property, with an index. It is also the row's concurrency token.
- `FieldClocks`: one `nvarchar(max)` column holding a JSON object from field name to stamp.
- `IsDeleted` and `DeletedAt`.
- A named query filter, **`NotDeleted`**, so ordinary queries never see tombstones. Pull opts out with `IgnoreQueryFilters(["NotDeleted"])`.

Clocks sit in one JSON column because the merge is the same for every table, and a new field needs no clock column. Nothing queries clocks in SQL.

### Push

- A field is applied, with its stamp, only if its stamp is **newer** than the stored clock. Otherwise the stored value and clock stay. Both outcomes are `accepted`. A newer stamp is stored even when the value is the same, because skipping it would let an older edit win later on the server while losing on the client that holds the newer clock.
- A delete always wins. It sets the tombstone. A later edit, a replayed delete or an insert with a tombstone's ID changes nothing.
- A mutation for an unknown ID creates the row through the table's factory, then applies its fields the same way.
- A mutation is `rejected`, with a reason, for an unknown table or field, a malformed stamp, or an insert whose ID already belongs to another space. That last check reads with `IgnoreQueryFilters(["Space"])`, and returns no data from the other space.
- **Push is idempotent without a log of mutation IDs.** A replayed mutation carries the same stamps and values, so nothing is newer and nothing changes. The client's `mutationId` is still sent and is echoed in each result, so the client knows which outbox entries to drop.
- **Clock skew:** a stamp more than **5 minutes** ahead of the server's time is clamped to the server's time, keeping its counter and node ID.
  - A replayed clamped mutation is clamped again to a later server time, so it re-stamps its fields with the same values. The values don't change, but the row gets a new `ChangeSeq`. Clamped stamps should be rare, so this is accepted.
  - The client that sent a clamped stamp still holds the unclamped one. So once a push is acknowledged, a client takes the server's value and clock for every field that has no pending change in its outbox.
- **Races:** two pushes that change the same row at once fail the `rowversion` check on save. The API answers **409 Conflict**, as it does for a lost unique-key race (ADR-0008), and the client retries the whole push. Because push is idempotent, the retry is safe.

### Pull

- `GET /api/v1/spaces/{spaceId}/sync/pull?cursor=<opaque>`. No cursor means from the start.
- The cursor is the base64url form of the last returned `rowversion`. Clients must treat it as opaque, so it can carry more later, such as a purge watermark.
- Each registered table reads its rows with `ChangeSeq` greater than the cursor and less than `MIN_ACTIVE_ROWVERSION()`, ordered by `ChangeSeq`. The engine merges the tables' rows in that order and returns a page of **500** rows at most, with `hasMore` when more are waiting.
- Live rows come whole, with their clocks, grouped by table. Tombstones come as IDs grouped by table.

### Protocol version

- Every sync call sends the header **`TaskHive-Sync-Protocol: 1`**.
- A missing or unsupported version gets **426 Upgrade Required**. The check runs after the space membership filter, so a caller outside the space still gets 404.

### Shared test vectors

`protocol/sync/test-vectors.json` holds cases for stamp ordering, clamping and the per-field merge: stored values and clocks, the incoming change, and the expected result. The server's unit tests run every case. The web (PA-111) and iPhone (PA-156) sync engines run the same file.

### Not in PA-109

- The 90-day tombstone purge and the `resyncRequired` answer. They need background work, which comes with the outbox (PA-257), and have their own ticket.
- Removals (rows the caller can no longer see). They need project access, which comes with PA-116.
- Server-stamped writes from agents and other direct API calls. The first ticket that adds such a write adds a server clock.

## Alternatives Considered

### Alternative 1: A table of applied mutation IDs
- **Pros**: Idempotency that doesn't depend on the merge rules.
- **Cons**: A table that must be written in the same transaction as each module's change, though every module has its own DbContext, and that must be purged.
- **Why not**: Last write wins by stamp already makes a replay a no-op.

### Alternative 2: Companion clock columns
- **Pros**: Typed, and visible in SQL.
- **Cons**: Every synced field doubles its columns, and the merge is written per entity.
- **Why not**: Nothing needs to query clocks, and one generic merge is less code to keep in step with two clients.

### Alternative 3: Stamps as JSON objects (`{ ms, counter, node }`)
- **Pros**: Self-describing.
- **Cons**: Every client and the server must parse and compare three parts, and the JSON column grows.
- **Why not**: A fixed-width string sorts correctly as text and is just as clear in logs.

### Alternative 4: A plain `since={seq}` number
- **Pros**: Readable in logs and tests.
- **Cons**: Clients would depend on its meaning, so adding a purge watermark later breaks them.
- **Why not**: ADR-0003 already chose an opaque cursor.

## Consequences

### Positive
- A module makes an entity synced by implementing `ISynced` and registering one sync table. No engine change, no new endpoint.
- Push needs no extra table or purge, and retrying it is always safe.
- Clients compare stamps as strings, in TypeScript and Swift alike.

### Negative
- The engine has no real table to sync until PA-116 or PA-138, so its end-to-end behaviour is tested with a test-only entity.
- A concurrent push to one row costs the client a retry.
- Clock values in JSON can't be checked by SQL constraints.

### Risks
- **A field without a sync descriptor.** It would change on the server but never reach clients. Each ticket that adds a synced field adds it to the table's descriptor and to an end-to-end sync test.
- **The `IgnoreQueryFilters(["Space"])` existence check.** It's a second exception to ADR-0007's rule. It must stay limited to the ID lookup and return nothing but a rejection.
