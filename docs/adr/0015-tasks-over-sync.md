# ADR-0015: Tasks: written through sync, read-only fields, and a pull scoped to one project

**Date**: 2026-12-25
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-118

## Context

PA-118 adds tasks. A task lives in a project, or stands alone in its owner's Single tasks. The spec (Tasks; Delegation and membership) gives it an assignee, a due date with an optional time, a star, and a lifecycle of active, completed and abandoned.

ADR-0012 gave projects per-table sync rules, and tasks fit them. Three things are new:

- **Access gained later.** A project's rows are touched when someone gains access, so they reach that person's next pull. ADR-0012 warned that touching every child row doesn't scale to tasks.
- **Values only the server knows.** Who created a task, when, and when it was closed must reach clients, but clients must not set them.
- **People who go.** An active task needs an assignee who can work on it, also after someone leaves the project or the space.

Sections (PA-117), agents (PA-128) and any web screen for tasks (PA-111, PA-133) don't exist yet.

## Decision

### The task

`TaskItem` is an aggregate in the Work module, table `work.Tasks`, wire name `tasks`. The name avoids `System.Threading.Tasks.Task`.

| Field | Values | Written by |
| --- | --- | --- |
| `name` | 1 to 255 characters, required | client |
| `projectId` | null for a single task; never changes (moving is PA-122) | client |
| `assigneeId` | a person, never null; defaults to the creator | client |
| `due` | null, `2026-12-28` or `2026-12-28T14:30` | client |
| `starred` | boolean, shared by everyone who sees the task | client |
| `status` | `Active`, `Completed` or `Abandoned`, in any order | client |
| `createdBy`, `createdAt`, `closedAt` | | server |

- **`due` is one field.** With separate date and time fields, two offline edits could leave a time without a date. It is stored in two columns, `DueDate` and `DueTime`, so later queries can use them. It has no time zone: 14:30 is 14:30 on each viewer's device.
- **The default assignee** is stamped with the time of the pushed `name`, not the server's. A client that creates a task offline, assigns it a minute later and pushes both must not lose the second edit.
- **`closedAt`** is the time of the edit that closed the task, taken from the stamp of `status`, and is cleared when the task becomes active again. Clients use it for the "today until 3 am" group, in the device's time zone.
- **Overdue** is worked out by clients from `due`.

### Permissions

| Action | Project task | Single task |
| --- | --- | --- |
| See | anyone who sees the project | its assignee |
| Create | Manager or Member | anyone in the space, for anyone in the space (Task Me) |
| Edit, assign, star, complete, abandon, restore | Manager or Member | its assignee, who can't be changed |
| Delete | Manager; space owner or admin who is a Manager or Member; the author within 5 minutes | its assignee |

- **Assignee:** a project task's assignee must be a Manager or Member of the project.
- **Space owner and admins** get no access from their space role, as ADR-0012 decided. The role only adds the right to delete in projects they already work in.
- **The author's 5 minutes** run on the server's clock, from when the task reached the server.
- **Ended projects:** their tasks are frozen. Every change is rejected until the project is restored.
- **Hidden tasks:** a mutation on a task the caller can't see is rejected with "The task was not found."

### When the assignee can no longer work on a task

Only active tasks change hands. Closed ones keep their assignee as history. All of these changes are server-stamped.

- **Leaving a project, being removed or becoming a Guest:** the tasks go to the manager who made the change, otherwise to the longest-standing manager. This happens in the same save as the membership change.
- **Leaving the space:** the `MemberDepartureHandler` of ADR-0012 also passes on tasks. Project tasks go to the space owner if they are a Manager or Member of the project, otherwise to its longest-standing manager. Active single tasks go to the space owner.
- **Restoring** a closed task whose assignee can't work in the project any more assigns it to the person who restores it.

"Longest-standing" is the lowest membership ID. IDs are UUIDv7, so they sort by creation time.

### Read-only sync fields

A sync table can declare `ReadOnly(name, get)`. Pull returns the field without a clock. Push rejects a mutation that carries it. A client takes the server's value whenever a field has no clock.

### A pull scoped to one project

`GET /api/v1/spaces/{spaceId}/sync/pull?projectId={id}&cursor={cursor}` returns the live rows of one project that the caller can see, from tables that declare `InProject(...)`. For now that is `tasks`.

- It pages like the normal pull. Its cursor belongs to this scoped pull and never replaces the main one.
- It returns no tombstones or removals.
- A hidden or unknown project gives an empty page, so the answer reveals nothing.

Clients (PA-111, PA-156) follow two rules:

- **A project arrives that the client doesn't hold:** it runs the scoped pull from an empty cursor until `hasMore` is false, and merges the rows as usual.
- **A project is removed or deleted:** it drops the project's tasks (ADR-0012).

Tasks are therefore never touched when access changes. Deleting a project does tombstone its tasks, so the 90-day purge (PA-495) can remove them.

## Alternatives Considered

### Alternative 1: Touch every task when access changes
- **Pros**: No new endpoint parameter, and no rule for clients.
- **Cons**: One person joining makes everyone download the whole project again, and the touch conflicts with concurrent edits.
- **Why not**: Comments and habits would multiply it.

### Alternative 2: Have clients push `closedAt`
- **Pros**: No read-only fields.
- **Cons**: `closedAt` and `status` could disagree after a merge.
- **Why not**: The stamp of `status` already holds the time.

### Alternative 3: Give tasks the space owner can't see to the owner anyway
- **Pros**: Follows the spec's original wording.
- **Cons**: The owner is responsible for tasks they can't open, or must be let into the project.
- **Why not**: ADR-0012 gives space owners no override.

## Consequences

### Positive
- Tasks work offline with the same protocol and permission model as projects.
- Gaining access to a project costs one download for one person.
- An active task's assignee can work on it, apart from the race below.

### Negative
- Clients must run a scoped pull when a project appears.
- After Task Me, the creator can't see the task. Their later edits are rejected, even in the same push, and so is a retried create. A client should fold unsent edits into the create.
- An offline edit to a task whose project has ended since is rejected and lost.
- A task deleted offline within 5 minutes but pushed later is not deleted, unless its author may delete it anyway.

### Risks
- **Assigning someone at the moment they leave.** Assignment and departure change different rows, so both can commit, and the task keeps an assignee who has gone. A Manager or Member can reassign it.
- **Access lost and regained between two pages of one pull.** The client may drop a task without noticing that the project was gone. A full resync repairs it.
- **Closed single tasks of a departed person** stay in the database, visible to nobody unless the person returns.
