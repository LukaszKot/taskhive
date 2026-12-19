# ADR-0010: Space lifecycle: emoji avatars, leave and delete rules, and the one-space policy through events

**Date**: 2026-12-15
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-112, PA-497

## Context

A user can belong to many spaces (ADR-0007), but until now each user had only the "Personal" space that onboarding creates. PA-112 adds the space lifecycle: create, switch, rename, set an avatar, leave and delete. The spec (Domain model, Space and Account) says:

- A space has a name and an avatar, and its settings are managed by its owner and admins.
- Members can leave a space. When the last member leaves, the space is deleted.
- Only the owner can delete a space, after typing its name. Removing a space deletes all its data.
- If the owner leaves, an admin (else any member) becomes owner.
- A user always has at least one space. A user who leaves, deletes or is removed from their last space gets a new empty space.

## Decision

### Avatar: an emoji and a colour

- A space's avatar is an optional emoji and a colour from a fixed palette: Red, Orange, Yellow, Green, Teal, Blue, Purple, Pink, Grey. New spaces are Blue.
- Both are columns on `spaces.Space`. The emoji is one text element (grapheme cluster) of at most 16 UTF-16 code units; the colour is stored by name.
- Clients draw the emoji, or the first letter of the name when there is none, on the colour.

### Endpoints

| Method and path | Who | Result |
| --- | --- | --- |
| `POST /api/v1/spaces` | any signed-up user | 201 with the space; the caller is its Owner |
| `PUT /api/v1/spaces/{spaceId}` | Owner, Admin | 200 with the space; 400 for an invalid name, emoji or colour; 403 for a Member |
| `DELETE /api/v1/spaces/{spaceId}/members/me` | any member | 204; 409 for an owner while other members remain |
| `DELETE /api/v1/spaces/{spaceId}` | Owner | 204; 403 for anyone else |

- `POST /api/v1/spaces` has no space in its route, so it lives in its own controller, `MySpacesController`, without `SpaceMembershipFilter`. Like onboarding, its handler enters the new space into `SpaceContext`. Every other endpoint stays under the filter, so a non-member still gets 404 (ADR-0007).
- A space name is trimmed and must be 1 to 100 characters. `SpaceName`, `SpaceEmoji` and `SpaceColour` are value objects in `Spaces.Domain/ValueObjects`: each is a `sealed record` whose `Create` returns a `Result`, so none can exist with an invalid value. A blank emoji means none, and no colour means Blue. EF converters store them as strings, and contracts keep plain strings.
- `ErrorType` gains `Forbidden` (403) and `Conflict` (409). A 403 is safe here: only members get past the filter, so it reveals nothing about the space.

### Leaving and deleting

- Leaving deletes the caller's membership, so it is a `DELETE` on `members/me`. PA-114's member removal uses the same resource, `DELETE /api/v1/spaces/{spaceId}/members/{memberId}`, with `me` as the caller's alias. When no member remains, the space is removed the same way as a delete: every module's `ISpaceDataEraser`, then the space (ADR-0007).
- An owner may leave only as the last member. While other members remain, leaving answers 409, and the owner has to hand over ownership first. PA-114 replaces this with the spec's automatic promotion (ADR-0011).
- The typed name is a check in the client only. The server enforces that only the owner deletes.

### "A user always has at least one space" is a policy that reacts to events (PA-497)

- When a space is deleted, or a member leaves, a user can be left with no space. The Spaces module will publish `SpaceDeleted` (space ID and former member IDs) and `MemberLeftSpace` (space ID and user profile ID) through the outbox of PA-257, in the same transaction as the change.
- A policy handler on the Service Bus consumer side creates a "Personal" space for each affected user who no longer has one. It runs in its own scope with its own `SpaceContext`, and it is idempotent: a user who already has a space is left alone, so a duplicate delivery does no harm.
- This waits for PA-257. Until PA-497 ships, a user who leaves or deletes their last space has no space, and clients show an empty state with "+ Add a Space".

## Alternatives Considered

### Alternative 1: An uploaded image as the avatar
- **Pros**: richer avatars.
- **Cons**: Blob Storage, upload links, resizing and size limits for a small switcher chip.
- **Why not**: an emoji and a colour need no infrastructure, sync as two short columns, and match the spec's switcher.

### Alternative 2: Create the replacement space in the leave or delete request
- **Pros**: no gap, no events.
- **Cons**: the request is already scoped to the old space. `SpaceContext` refuses a second space, and the write guard would stamp the new membership with the old space ID.
- **Why not**: working around the tenancy guard to create a space is the kind of exception ADR-0007 avoids.

### Alternative 3: Let `POST /me` create a space when the user has none
- **Pros**: works today, without the outbox.
- **Cons**: the policy then depends on a client calling onboarding, and two concurrent calls can create two spaces.
- **Why not**: the owner chose an event-driven policy delivered through the outbox (PA-497).

### Alternative 4: `POST /api/v1/spaces/{spaceId}/leave`
- **Pros**: names the action directly.
- **Cons**: a verb in the URL, and a second route beside PA-114's member removal for the same operation.
- **Why not**: leaving is deleting your own membership, so it belongs on the membership resource.

### Alternative 5: Separate endpoints for rename and avatar
- **Pros**: smaller requests.
- **Cons**: two endpoints, two isolation rows and two commands for one settings form.
- **Why not**: one `PUT` of the settings is enough.

## Consequences

### Positive
- Users can keep several spaces and switch between them.
- Deleting a space is reachable over HTTP, so the per-module erasers are now tested end to end.

### Negative
- Until PA-497, a user can end up with no space.
- An owner can't leave a shared space until PA-114.

### Risks
- **Leave and delete race.** Two members leaving at the same time can each see the other still there, leaving an empty space behind. Only reachable once invitations exist (PA-113). Closed by the membership concurrency token in ADR-0011.
