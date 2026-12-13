# ADR-0007: Tenancy: the space from the route, global query filters, client-driven onboarding, per-module hard delete

**Date**: 2026-12-10
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-108

## Context

Each space is a tenant, and its data is isolated from other spaces. Users and spaces are many-to-many, with the space roles Owner, Admin and Member (design spec: Domain model, Tenancy). Removing a space deletes all its data.

TaskHive is a modular monolith (ADR-0001). Every module owns a DbContext and a schema in one Azure SQL database, and every table carries the space ID (ADR-0003). Later stories add space-scoped endpoints: sync (PA-109), spaces (PA-112), and then the work, habits and agents modules. Each of them needs the same answers:

- which space a request is for;
- how a query can't reach another space's rows;
- how a user gets a first space;
- how a space's data is removed.

## Decision

### The Spaces module

`src/Modules/Spaces` owns three entities, all in the `spaces` schema:

- `UserProfile`: one per Entra `oid`, kept in `ExternalId` with a unique index. Name and email are copied from the token when the profile is created.
- `Space`: the tenant.
- `SpaceMembership`: a user in a space with a role, `Owner`, `Admin` or `Member`, stored as a string.

### Typed IDs

- IDs are value objects: `readonly record struct` wrappers around a `Guid`.
- `SpaceId` lives in SharedKernel (`ValueObjects/`), because every module's space-scoped rows carry it. Module-specific IDs, such as `UserProfileId`, live in their module's `Domain/ValueObjects`.
- EF Core value converters store them as `uniqueidentifier`. `SpaceScopedDbContext` registers the one for `SpaceId`.
- Contracts and the HTTP API keep plain `Guid`s.

### The space comes from the route, never the body

- Space-scoped endpoints live under `/api/v1/spaces/{spaceId}`.
- `SpaceMembershipFilter`, an action filter on every controller under that route, looks up the caller's membership by `oid` and `spaceId`, with `FindMySpaceQuery` from `TaskHive.Spaces.Contracts`, sent through Mediator (ADR-0008).
- **Not a member, or no such space: 404.** The two look the same, so a caller can't learn which space IDs exist.
- For a member, the filter enters the verified space ID into the scoped `SpaceContext` (SharedKernel). No request body is read for it. The only other caller of `SpaceContext.Enter` is onboarding, for the space it has just created. A request can't enter a second space.

### Global query filters and a write guard, in every module

Every module's DbContext derives from `SpaceScopedDbContext` in `src/BuildingBlocks/TaskHive.Persistence`, which adds two things:

- **A named query filter, `Space`,** on every entity that implements `ISpaceScoped` (SharedKernel). It is `SpaceId == SpaceContext.SpaceId`.
  - Outside a space route there is no current space. The filter then compares with an empty `SpaceId`, which no row has, so it fails closed.
  - A query that must cross spaces opts out with `IgnoreQueryFilters(["Space"])`. Today that's only the two user-centric lookups in the Spaces module, the membership check and "my spaces", because `SpaceMembership` is itself space-scoped.
- **A write guard** on `SaveChanges`:
  - It stamps the current space on every added `ISpaceScoped` entity.
  - It refuses to modify or delete one from another space.

The filter and the interceptor apply by type, so a new module's tables are covered as soon as their entities implement `ISpaceScoped`.

### Onboarding is client-driven and idempotent

- `GET /api/v1/me` never writes. It returns the caller's `oid`, name, email and spaces with their roles, and `spaces: []` before onboarding.
- `POST /api/v1/me` takes no body. If the caller has no profile, it creates the profile and a space named "Personal" with the caller as Owner, in one `SaveChanges`. It then returns the same body as `GET`.
  - Calling it again changes nothing.
  - When several first sign-ins race (web and iPhone), the unique index on `ExternalId` lets one insert win. The others get **409 Conflict** (ADR-0008) and re-read `GET /api/v1/me`.
- Clients call `GET /me` after sign-in and `POST /me` when `spaces` is empty.

### Hard delete through each module

- Removing a space deletes its rows, not tombstones (spec: "Removing a space deletes all its data").
- Every module with space-scoped tables registers an `ISpaceDataEraser` (SharedKernel). It deletes that module's rows for the space with `ExecuteDelete` and `IgnoreQueryFilters`.
- `DeleteSpaceCommand`, handled in the Spaces module, runs all the erasers, then deletes the space. Its memberships go with it through the `ON DELETE CASCADE` foreign key. The space isn't an eraser of its own, because it must be deleted last: while it exists, its owner keeps their membership and can retry a delete that failed partway.
- There is no transaction across the modules' DbContexts. If a delete fails partway, the space still exists, and running the delete again finishes it.
- PA-112 exposes it as the owner-only `DELETE /api/v1/spaces/{spaceId}`.

### Isolation tests

`tests/TaskHive.IntegrationTests/CrossSpaceIsolationTests` holds one row per space-scoped endpoint: method, path with `{spaceId}`, and an optional body. For each row:

- a member of another space gets 404, and the target space reads the same afterwards;
- an unknown space gets 404;
- a member of the space gets through.

**Every story that adds a space-scoped endpoint adds its row.**

## Alternatives Considered

### Alternative 1: The space from a header or the request body
- **Pros**: shorter URLs.
- **Cons**: the space travels apart from the resource, and it's easy to trust a body value by mistake.
- **Why not**: PA-108 requires the route.

### Alternative 2: 403 for non-members
- **Pros**: clearer while debugging.
- **Cons**: confirms that a space ID exists.
- **Why not**: 404 hides it at no cost.

### Alternative 3: Create the profile and space on any first request
- **Pros**: clients need no onboarding call.
- **Cons**: a database lookup on every request, and a GET that writes.
- **Why not**: clients already call `/me` after sign-in, and an explicit POST keeps GET safe.

### Alternative 4: Row-level security in SQL Server
- **Pros**: enforced by the database, even for raw SQL.
- **Cons**: a session context on every connection, and policies to keep in step with every table's migration.
- **Why not**: EF Core is the only data access path. Filters and the interceptor cover it with less to maintain. RLS can be added later as a second layer.

## Consequences

### Positive
- A space-scoped query can't return another space's rows unless it says so by name.
- New modules get isolation by implementing `ISpaceScoped` and registering an eraser.
- One test row per endpoint proves isolation from outside, against the shipped image.

### Negative
- Hard delete has no HTTP test until PA-112 adds the endpoint.
- Every module's DbContext has to derive from `SpaceScopedDbContext` and call `base.OnModelCreating` last. Forgetting either is a review item, not a build error.

### Risks
- **A module forgets its eraser.** Its rows would outlive the space. PA-112's delete test should check every module's tables for the deleted space.
- **`IgnoreQueryFilters` misuse.** Any new call is a review item and should name only the `Space` filter.
