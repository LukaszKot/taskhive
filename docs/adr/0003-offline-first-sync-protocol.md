# ADR-0003: Offline-first sync protocol: pull/push, last write wins per field, SignalR notifications

**Date**: 2026-12-03
**Status**: proposed
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-100

## Context

TaskHive has two clients, a React web app and a native iPhone app. Both must work fully offline and show changes from others in real time while online (`docs/design-spec.md`, Sync and offline). Agents work online only, through the REST API and MCP.

Earlier decisions set the frame:

- ADR-0001 makes the backend one API host, with background work going through an outbox and Azure Service Bus.
- ADR-0002 puts the data in one Azure SQL database, where every table carries the space ID and a soft-delete flag. It also gives TaskHive an Azure SignalR Service instance in Serverless mode that only sends from server to clients, and lets the API scale to zero.
- The spec settles conflicts: if one field was changed in two places, the last change wins.

This ADR records how the clients and the API exchange changes, what "last" means, how deletes travel, how clients learn that something changed, and which local store each client uses.

Two parts of the spec needed sharpening and were changed with this ADR:

- The spec said comments and habit logs are only ever added. In fact comments can be edited and deleted, and undoing a day deletes that day's habit logs. Only *creating* them never conflicts.
- The spec suggested WatermelonDB for the web app. Its web adapter runs on LokiJS, which is no longer maintained, and upstream WatermelonDB shows little activity ([PR #1989 discussion](https://github.com/Nozbe/WatermelonDB/pull/1989)).

## Decision

### Local stores

- **Web:** [Dexie.js](https://dexie.org/) on IndexedDB, with a small sync engine of our own.
- **iPhone:** SQLite.

Both clients read and write only their local store. The UI never waits for the network. Each client keeps an **outbox** of local field changes that haven't been pushed yet. Both clients implement the same protocol, described below. Neither depends on a sync library's own wire format.

### Identifiers

Clients generate IDs (UUIDv7) for new rows. A row created offline needs no round-trip to the server, and two clients can never create the same row. That's why **adding** a comment, a checklist item or a habit log never conflicts.

### What the server stores per synced row

- `SpaceId`, as for every table (ADR-0002).
- `ChangeSeq`: a SQL Server `rowversion`. It changes on every write and is unique across the database.
- A **clock per field** for every field a client can change: the HLC stamp of the write that set its current value (see below). Whether the clocks sit in companion columns or in one JSON column is left to PA-109.
- `IsDeleted` plus `DeletedAt`, the tombstone.

### Clocks: what "last" means

"Last" is the time of the **edit on the client**, not when the server received it. Otherwise an edit made offline yesterday and pushed today would overwrite a teammate's edit from this morning.

- Each client keeps a **hybrid logical clock (HLC)**: wall-clock milliseconds, a counter, and the client's node ID. The clock only moves forward. It also moves past any stamp the client receives, so a phone with a slow clock still orders its own edits after what it has seen.
- Stamps compare by milliseconds, then counter, then node ID, so two stamps are never equal.
- The server doesn't trust client clocks blindly. A stamp more than a set amount ahead of the server's time is clamped to the server's time. The amount is set in PA-109.
- Writes that come straight through the API (agents, MCP, the web app's online-only screens, if any) get their stamps from the server.

### Pull

`GET /sync/pull?cursor=<opaque>` returns what changed since the cursor, in pages:

- Rows grouped by table. Each changed row comes **whole**, with its clocks per field.
- Tombstones as IDs per table.
- **Removals:** rows from a space or project the caller can no longer see, so the client drops them.
- `cursor` for the next call, and `hasMore`.
- Only what the caller has access to. Permissions are checked in the API, once, as the spec requires.

The server reads rows with `ChangeSeq` greater than the cursor and below `MIN_ACTIVE_ROWVERSION()`. A transaction that got its `rowversion` earlier but hasn't committed yet would otherwise be skipped forever once the cursor moved past it.

If the cursor is older than the tombstone retention window (below), the response is `resyncRequired`. The client then downloads everything again and keeps its outbox.

### Push

`POST /sync/push` takes a batch of mutations. Each mutation carries:

- a **client mutation ID**, so a retried push isn't applied twice;
- the table and row ID;
- per changed field, the new value and its HLC stamp; or a delete with its stamp.

The server merges **field by field**. It applies an incoming value only if its stamp is newer than the field's stored clock. Otherwise it keeps the stored value. Both outcomes count as success, because the client converges on its next pull either way. Each mutation's permissions are checked on its own. A rejected mutation comes back with a reason, and the client drops it from its outbox and takes the server's state on the next pull.

On reconnect, and after every push, the client pulls.

### Merging on the client

Pulled rows go through the same rule as on the server. A remote field only overwrites the local field if its clock is newer. So a pending local edit isn't lost when a pull arrives before the push. Both sides apply the same comparison to the same stamps, so they end up with the same values.

### Deletes

- Deletes are **soft**: the row is kept as a tombstone, so clients that were offline learn about the delete.
- **A delete always wins.** A concurrent edit to a deleted row is ignored, whatever its stamp, because the spec makes deletion permanent. There is no undelete through sync.
- Undoing a habit day deletes that day's logs as tombstones.
- Tombstones are purged after **90 days**. A client whose cursor is older does a full resync (see Pull).

### Real-time notifications

SignalR runs in Serverless mode and sends only from server to clients (ADR-0002).

- Each client joins **one group per space** it belongs to. Negotiation adds the groups.
- After a write commits, the API sends `{ spaceId, seq }` to that space's group. The message carries **no data**. Clients pull when they receive it. Permissions stay in one place, the pull, and messages stay small.
- Messages are **coalesced per space** over a short window, so a burst of writes sends one message. This protects the Free tier's 20,000 messages a day.
- Delivery is best effort. Clients also pull when they connect or reconnect, and when the app comes to the foreground, so a missed message only delays a change.

### Agents

Agents work online only, through the REST API and MCP. Their writes take the same merge path as a push, with stamps from the server, so a person's offline edit and an agent's edit are compared the same way.

### Protocol version

Clients send their protocol version with every sync call. The server answers a version it no longer supports with `426 Upgrade Required`, and the app asks the person to update. Changes to the protocol stay backward compatible for as long as an older version is still supported.

### Out of scope

- The order of items in a list (tasks in a section, sections in a project). A sort key that is a single field, such as fractional indexing, fits this protocol, but its choice belongs to the ticket that builds ordering.
- Attachments' file content. It goes straight to Blob Storage through SAS links (ADR-0002). Only the attachment's metadata row syncs.

### Sequence: an offline edit, a reconnect and a conflict

```mermaid
sequenceDiagram
    autonumber
    participant P as iPhone (SQLite)
    participant API as TaskHive API
    participant DB as Azure SQL
    participant S as SignalR (Serverless)
    participant W as Web (Dexie)

    Note over P: Goes offline
    P->>P: Edit task T: title = "Call bank" (HLC 10:00)<br/>Write locally, add to outbox

    W->>W: Edit task T: title = "Call the bank", due = Fri (HLC 10:05)
    W->>API: POST /sync/push [T.title @10:05, T.due @10:05]
    API->>DB: Merge per field: both newer than stored, apply<br/>ChangeSeq = 101
    API->>S: Notify space group { spaceId, seq: 101 }
    S--)P: (offline, not delivered)
    S--)W: { spaceId, seq: 101 }
    W->>API: GET /sync/pull?cursor=100
    API-->>W: T (title @10:05, due @10:05), cursor 101

    Note over P: Back online (10:30)
    P->>API: POST /sync/push [T.title @10:00]
    API->>DB: Conflict: 10:00 is older than stored 10:05, keep stored title<br/>(no change, no notification)
    API-->>P: ok, remove from outbox
    P->>API: GET /sync/pull?cursor=100
    API-->>P: T: title "Call the bank" @10:05, due Fri @10:05
    P->>P: Local merge: both remote clocks newer, take both
    Note over P,W: Both clients show "Call the bank", due Fri
```

If the iPhone's edit had been newer (say 10:10), step 11 would apply it with a new `ChangeSeq` and notify the space, and the web app would pull the iPhone's title.

## Alternatives Considered

### Alternative 1: CRDTs (Automerge, Yjs)
- **Pros**: Merge without losing either side's work, even inside one text field. Mature libraries for JavaScript.
- **Cons**: Each document carries its change history, which grows and needs compaction. The server would have to store and merge CRDT documents instead of plain SQL rows, so EF Core queries, permissions and reports would work on a copy. There's no Swift library on the same footing as the JavaScript ones.
- **Why not**: TaskHive's fields are short values (title, date, assignee, status), where last write wins is what people expect. The spec already chose last write wins per field. A CRDT's cost buys little here.

### Alternative 2: Last write wins for whole records
- **Pros**: Simpler: one clock per row, and no merge per field.
- **Cons**: Two people changing *different* fields of the same task lose one change. One sets the due date, the other renames it, and one of the two disappears.
- **Why not**: It contradicts the spec, which wins per field, and it loses work in the most common case of two edits to one task.

### Alternative 3: Online-only clients
- **Pros**: No local store, no sync protocol, no conflicts. The server is always right.
- **Cons**: Nothing works without a connection. Every screen waits for the API, including the cold start after the API scaled to zero (ADR-0002).
- **Why not**: The spec requires both clients to work fully offline, and the offline clients are what hide the cold starts.

### Alternative 4: Last write wins by the time the server receives it
- **Pros**: No client clocks to trust. The server's clock alone decides.
- **Cons**: An edit made offline and pushed later always wins, however old it is.
- **Why not**: For an offline-first app, that loses newer work whenever someone reconnects.

### Alternative 5: WatermelonDB for the web app
- **Pros**: Built for offline-first sync, with change tracking per column. The spec named it as a reference.
- **Cons**: On the web it runs on LokiJS, which is unmaintained. It keeps data in memory and saves to IndexedDB in chunks, and two tabs can overwrite each other's saves. Upstream shows little activity, and the maintained forks target React Native.
- **Why not**: The web store would rest on an unmaintained base. The iPhone app needs its own engine for the protocol anyway, so WatermelonDB's built-in sync saves little.

### Alternative 6: SQLite compiled to WebAssembly on OPFS for the web app
- **Pros**: The same SQL schema and queries as the iPhone's SQLite store.
- **Cons**: It needs a worker, the Origin Private File System, and in some setups COOP/COEP headers on the static site. Several tabs at once need coordination.
- **Why not**: It's more moving parts than an IndexedDB wrapper for a schema of a few dozen tables. It stays an option if queries in Dexie turn out too slow.

### Alternative 7: RxDB for the web app
- **Pros**: Maintained, with its own replication protocol and reactive queries.
- **Cons**: The faster storage engines (OPFS, SQLite) are paid premium plugins. Its replication protocol would still need a Swift counterpart.
- **Why not**: Dexie covers the local store for free, and the protocol is ours either way.

## Consequences

### Positive
- Both clients work fully offline, and the UI never waits for the network or the API's cold start.
- Edits to different fields of the same row both survive. Edits to the same field resolve by when they were made, the same way on every client.
- Plain SQL rows stay the master copy, so EF Core, permissions and reports work on the real data.
- Notifications carry no data, so permissions are checked in one place and the SignalR Free tier lasts longer.
- One protocol for both clients, owned by us, with no client library's wire format to follow.

### Negative
- **Two sync engines to write**, one in TypeScript and one in Swift, plus the server's merge. Each must follow the same rules exactly.
- **Clocks per field** add storage and code to every synced table.
- **A losing edit disappears without notice.** Last write wins doesn't tell the person whose title was overwritten. The activity log still records both edits.
- **No undelete through sync.** A deleted row stays deleted, even if another client edited it later.
- **A long-offline client re-downloads everything** after 90 days.

### Risks
- **Clock skew.** A client with a clock far ahead could win every conflict. Mitigation: the server clamps stamps ahead of its own time, and HLCs move past every stamp they receive.
- **The two clients drift apart.** A subtle difference in merge rules would make data diverge silently. Mitigation: shared protocol test vectors (input stamps and values, expected result) run by the server and both clients, set up in PA-109.
- **SignalR Free's message limit.** Many writes across spaces could hit 20,000 messages a day. Mitigation: coalesce per space, and watch the metric. Clients still catch up by pulling.
- **Browsers evicting IndexedDB.** Safari can delete a site's storage that hasn't been used for a while, and unpushed changes would be lost. Mitigation: ask for persistent storage (`navigator.storage.persist()`), and push as soon as the connection allows.
- **`rowversion` and long transactions.** A long-running transaction holds back `MIN_ACTIVE_ROWVERSION()`, so pulls stall until it commits. Mitigation: keep write transactions short, and run bulk jobs, such as the import, in batches.
