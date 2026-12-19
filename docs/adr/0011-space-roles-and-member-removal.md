# ADR-0011: Space roles, ownership hand-over and member removal

**Date**: 2026-12-18
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-114

## Context

ADR-0010 added leaving and deleting a space, but an owner could leave only as the last member, and nobody could change roles or remove a member. The spec (Collaboration, Roles and permissions) says:

- The owner can do everything an admin can, plus delete the space. The owner can hand ownership to another member and becomes an admin. An owner who leaves may name the next owner; otherwise the longest-standing admin, else the longest-standing member, becomes owner.
- An admin invites, accepts and removes members, promotes and demotes admins, and manages space settings. An admin can't remove the owner or transfer ownership.
- A member creates and joins projects, assigns tasks, comments and leaves the space.
- When a member is removed, their active tasks are reassigned to the space owner, their comments stay marked as from a former member, and their projects are kept.

Invitations (PA-113), projects (PA-116), tasks (PA-118) and comments (PA-125) don't exist yet.

## Decision

### Permissions

The rules live on the `Space` aggregate. Each method takes the acting member and returns a `Result`, so the handlers only load the space and call it.

| Action | Owner | Admin | Member |
| --- | --- | --- | --- |
| List members | yes | yes | yes |
| Make a member an admin, or an admin a member | yes | yes | 403 |
| Make another member the owner | yes, and the owner becomes an admin | 403 | 403 |
| Change the owner's role | only by handing over ownership | 403 | 403 |
| Remove an admin or a member | yes | yes | 403 |
| Remove the owner | n/a | 403 | 403 |
| Remove yourself | 400, leave instead | 400, leave instead | 400, leave instead |
| Leave | yes, a successor becomes owner | yes | yes |

A target who isn't a member answers 404. Setting the role someone already has changes nothing and succeeds.

### Endpoints

All of them sit under `SpaceMembershipFilter`, so a non-member gets 404 (ADR-0007).

| Method and path | Result |
| --- | --- |
| `GET /api/v1/spaces/{spaceId}/members` | 200 with every member: ID, name, email, role, when they joined, and whether it is the caller (`isYou`) |
| `PUT /api/v1/spaces/{spaceId}/members/{memberId}` with `{ "role": "Admin" }` | 204; 400 for an unknown role; 403; 404 |
| `DELETE /api/v1/spaces/{spaceId}/members/{memberId}` | 204; 400 when it is the caller; 403; 404 |
| `DELETE /api/v1/spaces/{spaceId}/members/me?successorId={memberId}` | 204; 404 when the successor isn't a member |

- `memberId` is the member's user profile ID. `me` stays the caller's alias, as in ADR-0010, and a literal route segment wins over the `{memberId:guid}` template.
- Removing yourself by your own ID answers 400: a member leaves only through `members/me`. Leaving and removing stay two operations with their own rules, and only leaving deletes the space when the last member goes or names the next owner.
- A role change answers 204, not the member: making someone owner changes two memberships, so clients re-read the list.
- Roles are matched exactly: `Owner`, `Admin` or `Member`.
- `successorId` is used only when the owner leaves. Without it, the earliest-joined admin becomes owner, else the earliest-joined member.

### "Longest-standing" needs a join date

- `spaces.Memberships` gains `JoinedAt`. The migration fills existing rows from the space's `CreatedAt`, which is exact today: until invitations exist, every membership was created with its space.
- Ties, which only seeded test data can produce, are broken by user profile ID.

### Membership changes are serialised per space

- `spaces.Spaces` gains `MembershipVersion`, an EF concurrency token. Every change to a space's memberships increments it, so EF adds the old value to the `UPDATE`'s `WHERE`.
- Two concurrent changes to the same space can't both commit. The loser gets a `DbUpdateConcurrencyException`, which the API already answers with 409. This closes the leave-and-delete race listed under Risks in ADR-0010: two members leaving at once can no longer leave an empty space behind or a space without an owner.

### Removing a member's work is left to the modules that own it

- PA-114 removes the membership only. Reassigning active tasks to the owner (PA-118), marking comments as from a former member (PA-125) and keeping projects (PA-116) belong to tickets whose data doesn't exist yet.
- Each of those modules will implement an in-process hook in `SharedKernel`, called by the Spaces module in the same transaction as the removal, the same way `ISpaceDataEraser` runs on a space delete. A removal then can't leave tasks assigned to someone outside the space. The hook is added with its first implementation, not before.
- Leaving and being removed both end a membership, so both will run the hook.

## Alternatives Considered

### Alternative 1: An endpoint for the owner's hand-over
- **Pros**: names the action; no special meaning for the role `Owner`.
- **Cons**: a second route that changes the same two memberships a role change does.
- **Why not**: making someone `Owner` with the same `PUT` is enough. The aggregate demotes the old owner in the same change.

### Alternative 2: Pick the successor by the oldest user profile
- **Pros**: no migration; profile IDs are UUIDv7, so they sort by creation.
- **Cons**: it picks the oldest account, not the longest-standing member, which the spec asks for once invitations exist.
- **Why not**: a join date is one column and matches the rule exactly.

### Alternative 3: Publish `MemberRemovedFromSpace` through the outbox
- **Pros**: the Spaces module doesn't know who reacts.
- **Cons**: blocked by PA-257, and the reassignment would commit later than the removal, so a task could point at a non-member for a while.
- **Why not**: the same-transaction hook keeps it consistent, and `ISpaceDataEraser` already works this way.

### Alternative 4: Lock the space row with `UPDLOCK` while changing memberships
- **Pros**: the second request waits instead of failing.
- **Cons**: raw SQL or a provider-specific hint in each handler.
- **Why not**: a concurrency token is plain EF. The 409 path already exists, and a client can retry.

## Consequences

### Positive
- An owner can leave a shared space, and the space always keeps one owner.
- Concurrent membership changes in one space can't corrupt it.

### Negative
- Until PA-118, PA-125 and PA-116, removing a member does nothing to their work, because there is no work yet.
- Every membership change writes to the space row as well.

### Risks
- **Emails are visible to every member of a space.** That fits a space of a few collaborators. Revisit if spaces become larger.
