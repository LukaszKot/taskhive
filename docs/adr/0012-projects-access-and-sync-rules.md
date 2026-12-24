# ADR-0012: Projects: access and roles enforced by per-table sync rules, removals on pull, member departure through the outbox

**Date**: 2026-12-20
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-116

## Context

PA-116 adds projects, the first real synced entity. The spec (Projects; Roles and permissions; Project access) asks for:

- **Fields:** name, purpose and colour. The creator becomes Manager.
- **Access:** open (every space member), limited (selected people) or private (the creator only).
- **Project roles:**
  - Manager: settings, access, people, end and delete. The last Manager hands over before leaving.
  - Member: tasks and comments.
  - Guest: view and comment only.
- **Favourites and following.** A favourite is followed automatically.
- **Ending and deleting.** An ended project can be restored. Deleting needs the project ended first.
- **Space members leaving.** When someone leaves or is removed from the space, their projects are kept.

The sync engine from PA-109 (ADR-0009) can't enforce any of this yet:

- It scopes rows by space only.
- It doesn't know who the caller is.
- It checks no permission per mutation, although ADR-0003 says every mutation's permissions are checked on their own.
- It returns no removals, the rows a caller can no longer see, which ADR-0003 requires.
- It has no server clock.

ADR-0011 planned an in-process hook for a departing member, called by Spaces in the same transaction as the removal. That needs a transaction across module DbContexts, which ADR-0007 rules out. Modules stay independent instead: a departure reaches Work as an event through the outbox (PA-257), as ADR-0010 already does for `MemberLeftSpace`.

## Decision

### A Work module

Projects live in a new **Work** module (ADR-0001), with schema `work`. Three entities are synced, each with a random UUIDv7 ID chosen by the client:

| Table (wire name) | Synced fields | Notes |
| --- | --- | --- |
| `Projects` (`projects`) | `name`, `purpose`, `colour`, `access`, `state` | `Revision`, on all three tables, is server-only (see Removals and touches) |
| `ProjectMembers` (`projectMembers`) | `projectId`, `userProfileId`, `role` | Unique `(ProjectId, UserProfileId)` among live rows |
| `ProjectPreferences` (`projectPreferences`) | `projectId`, `userProfileId`, `favourite`, `following` | One per person and project, seen only by its owner, and only while they can see the project |

Field values:

- **Text fields:** `name` is 1 to 100 characters. `purpose` is optional, up to 2000 characters.
- **Fixed values:**
  - `colour`: one of the space palette, default `Blue`. `SpaceColour` moves to SharedKernel as `Colour`.
  - `access`: `Open`, `Limited` or `Private`, default `Open`.
  - `state`: `Active` or `Ended`.
  - `role`: `Manager`, `Member` or `Guest`.
- **Matching:** values are matched exactly, as space roles are.
- **IDs that never change:** `projectId` and `userProfileId` are set when a row is created and can't change.
- **Rejoining:** after leaving, a person rejoins with a new row. Delete always wins (ADR-0003), so a membership can never be revived.

### Every project write goes through sync push

There are no REST endpoints for projects. Creating a project, editing it, adding people, changing roles, joining, leaving, favourites, ending, restoring and deleting are all mutations pushed to the sync endpoint. This keeps every change editable offline. Typing a project's name to confirm deletion is a client-side step.

### Who the caller is

- `UserProfileId` moves from the Spaces domain to SharedKernel, as `SpaceId` did. Other modules can then name a person without referencing Spaces.
- `SpaceContext` holds the caller's `MemberId` (their user profile ID) beside the space. `SpaceMembershipFilter` enters both.
- Spaces returned by `GET /me` and `GET /spaces/{spaceId}` carry `memberId`, so a client knows the ID it pushes for itself.

### Per-table sync rules

A sync table can be registered with rules:

```csharp
public interface ISyncRules<TEntity> where TEntity : class, ISynced
{
    Expression<Func<TEntity, bool>> VisibleTo(SyncCaller caller);
    Task<Result> CanApplyAsync(SyncWrite<TEntity> write, CancellationToken cancellationToken);
    Task AppliedAsync(SyncWrite<TEntity> write, CancellationToken cancellationToken);
}
```

- **`CanApplyAsync`** runs before a mutation is applied.
  - It returns a `Result`. The error's description goes back to the client as a rejection, and the client drops the mutation from its outbox.
  - Visibility comes first. A mutation on a row the caller can't see is rejected, whatever it carries. Every space member learns hidden rows' IDs from removals, so accepting a write that happens to match the stored values would let someone test guesses.
  - On a visible row, rules judge only the fields a mutation actually changes: a newer stamp and a different value. So a write that changes nothing, such as a replay, is allowed and push stays idempotent.
  - A newer stamp on an unchanged value is stored, as ADR-0009 requires, only if the rules would let the caller change that field. Otherwise the write is accepted and the stamp dropped. Without this, anyone who can see a project could push its current name with a stamp slightly ahead, and a manager's next edit would lose.
  - A mutation on a tombstone is accepted without calling the rules, as before.
  - A mutation that creates and deletes an unknown row at once is accepted and stores nothing.
- **`AppliedAsync`** runs after the merge with the fields that were applied. It makes the server-side changes described below, in the same save.
- **`VisibleTo`** decides which rows a caller pulls.
- **Default:** tables registered without rules use `SpaceWideRules`, where everyone in the space sees and writes everything. The engine's test tables keep working unchanged.

### Project permissions

The rules live in a `ProjectTeam` in the Work domain: a project and its live members. Its `Can…` methods only answer whether something is allowed and change nothing. `Depart` changes the team when someone leaves the space.

| Action | Manager | Member | Guest | Space member not in the project |
| --- | --- | --- | --- | --- |
| See the project, its members and its settings | yes | yes | yes | only if `Open` |
| Create a project (and become its Manager) | | | | yes |
| Edit name, purpose and colour | yes | rejected | rejected | rejected |
| Change access | yes | rejected | rejected | rejected |
| Join, as Member, by adding yourself | n/a | n/a | n/a | only if `Open` and `Active` |
| Add someone, in any role | yes | rejected | rejected | rejected |
| Change someone's role | yes | rejected | rejected | rejected |
| Remove someone | yes | rejected | rejected | rejected |
| Leave | yes, unless the last Manager | yes | yes | n/a |
| End or restore | yes | rejected | rejected | rejected |
| Delete | yes, once ended | rejected | rejected | rejected |

Further rules:

- **Space owner and admins:** they have **no override**. Only project roles count, so a private project is invisible even to the space owner.
- **Adding people:** only space members can be added. Work asks Spaces through `ISpaceMembersProvider`, a read-only provider in Spaces.Contracts. Until sharing with another space exists, a Guest is a space member too.
- **Private projects:**
  - Nobody can be added to one.
  - Switching a project to `Private` is rejected while it has other members. Members are never removed automatically.
- **Last Manager:** can't leave, and can't be demoted.
- **Ended projects:** they reject joins, additions and edits to name, purpose, colour and access. Leaving, removing someone, changing a role and setting preferences still work, so nobody is stuck in an ended project. An edit in the same mutation as the restore is allowed.
- **Hidden projects:** a mutation on a project the caller can't see is rejected with "The project was not found.", so the reason doesn't reveal that it exists.

### Server-side changes and the server clock

- **Server clock:** `Hlc.Server(now, after)` gives a stamp with the server's time and node ID `server`. When `after` is at or ahead of now, it moves the counter on instead, so a server write still beats a client stamp up to five minutes ahead (the clamp in ADR-0009).
- **Creating a project:** adds a `Manager` row for the creator, with server stamps. This happens only when the row is created, so a replayed create adds nothing.
- **Favouriting:** setting `favourite` to true also sets `following` to true, with the favourite's own stamp, if that stamp is newer than following's. A follow can then be undone on its own, and the favourite stays.
- **Deleting a project:** tombstones its member and preference rows.

### Removals and touches

Pull applies each table's `VisibleTo` in SQL:

- Live rows the caller can see come whole.
- Live rows the caller can't see come as IDs under a new **`removals`** key, grouped by table. The client drops them, together with anything under a removed project.
- Tombstones go to everyone, as IDs, as before.

A row reaches a caller only when its `ChangeSeq` moves past the caller's cursor. So any change to who can see a project **touches** the project row and all its live member and preference rows: it increments their server-only `Revision`, which gives them a new `ChangeSeq`. The changes that do this are:

- an access change;
- a membership being added or removed;
- handling a departure.

A caller who loses access then pulls removals. A caller who gains access pulls rows they had skipped or dropped earlier, their own favourite included.

A role change doesn't change who can see the project, so it touches only the project row.

The touches are tracked changes in the same save, not `ExecuteUpdate`. A separate update could commit before the change it marks and be skipped for good.

Because every membership write touches the project row, its `rowversion` also serialises the last-Manager rule. Two Managers demoting themselves at once can't both commit. The loser gets 409, retries, and is rejected.

### Member departure through the outbox

There is **no transaction across modules**; ADR-0007 stands. This replaces ADR-0011's in-process hook.

- **Spaces publishes** `MemberLeftSpace` and `MemberRemovedFromSpace` (space ID and user profile ID) through the outbox of PA-257. The outbox message is written in the same Spaces transaction as the membership change. `MemberLeftSpace` is the event ADR-0010 already plans; PA-116 adds whichever of the two isn't published yet. When the last member leaves, the space is deleted through `ISpaceDataEraser` instead, and no departure is handled.
- **Work consumes** both events, through Spaces.Contracts:
  - It tombstones the person's project memberships and preferences. Their projects are kept.
  - Where they were the last Manager, the space owner becomes Manager. If the owner is already in the project with another role, that row is promoted. This includes their private projects, which stay private to the new Manager. The owner is read through `ISpaceMembersProvider` when the event is handled, not through a Mediator query, so an owner who left has already been replaced by the one they named.
  - Everything is server-stamped and touched, so other members pull the change.
  - Handling is idempotent: the inbox (ADR-0013) skips a duplicate, and a second run would find no live rows of that person.
  - It does nothing if the space is gone, or if the person is a member of the space again by the time the event is handled.
- **Until the event is handled**, the departed person still has project rows. They can't use them: every sync call goes through `SpaceMembershipFilter`, which answers 404 to anyone outside the space.
- PA-116 is therefore blocked by PA-257.

### The first space data eraser

Work registers the first **`ISpaceDataEraser`**. It hard-deletes preferences, members and projects with `IgnoreQueryFilters`, ignoring both the `Space` and `NotDeleted` filters.

## Alternatives Considered

### Alternative 1: REST commands for project writes, sync only pulls
- **Pros**: Permissions sit in ordinary handlers; the engine needs no rules hook.
- **Cons**: Projects can't be created or edited offline, and two write paths reach the same rows.
- **Why not**: TaskHive is offline-first (ADR-0003).

### Alternative 2: Track what each client has seen, to compute removals
- **Pros**: Exact removals, no touched rows.
- **Cons**: Server state per device, which ADR-0003 avoided on purpose.
- **Why not**: Touches give the same result with the existing cursor.

### Alternative 3: Membership IDs derived from project and person
- **Pros**: Two offline devices adding the same person make one row.
- **Cons**: Delete always wins, so someone who left could never rejoin.
- **Why not**: A duplicate add is rare and is simply rejected.

### Alternative 4: Space owner and admins act as Manager of every project
- **Pros**: Nobody gets locked out of a project.
- **Cons**: Contradicts "Private: the creator only".
- **Why not**: The departure handling already hands manager-less projects to the space owner.

### Alternative 5: An in-process hook in one transaction across modules (ADR-0011)
- **Pros**: The departure and its effect on projects commit together; nothing waits for the outbox.
- **Cons**: Every module DbContext must share one connection and transaction, coupling the modules' persistence.
- **Why not**: Modules stay independent. The delay is harmless because a departed person can no longer reach the space.

## Consequences

### Positive
- Project permissions are enforced per mutation, offline edits included.
- Clients drop data they lost access to, and receive data they gained access to, without a full resync.
- Spaces and Work stay independent: no shared connection or transaction.

### Negative
- PA-116 waits for the outbox (PA-257).
- For a short while after a departure, the person still holds project rows that other members pull.
- Pull runs a visibility subquery per table.
- Hidden rows reveal their IDs, though no data, through removals and tombstones.

### Risks
- **Touching every child row doesn't scale to tasks.** It is fine for project members. Tasks (PA-118) will need a pull scoped to one project when access is gained.
- **The same preference created on two offline devices.** The second is rejected, and that toggle is lost.
- **A write that overlaps a departure.** A push that adds someone checks their space membership, then saves in the Work module. If the person leaves in between and the event is handled before that save, their row stays, because no later event removes it. The event is published up to five seconds after the departure, so the push would have to stall for that long. The person can't use the row, and a Manager can remove it.
- **A write that overlaps a space delete.** The eraser runs before the space row is deleted (ADR-0007), so a push already past the membership filter can add rows that outlive the space. Nobody can reach them. Erasing again on `SpaceDeleted` (PA-497) would close this.
- **A rejected edit stays on the client.** A rejection doesn't change the row, so the next pull doesn't return it, and ADR-0003's "takes the server's state on the next pull" isn't enough. Before PA-111 builds the web client, either the push result must carry the current row, or clients must keep the last server copy to roll back to.
- **An event that is never handled.** The person's project rows would stay. PA-257 guarantees delivery, and consumers tolerate duplicates.
- **Visibility expressions must test `IsDeleted` themselves.** Pull ignores the `NotDeleted` filter for the whole query, subqueries included.
