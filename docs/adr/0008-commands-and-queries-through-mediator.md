# ADR-0008: Commands and queries through Mediator, with handlers in each module's Application layer

**Date**: 2026-12-12
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-108

## Context

The first use cases (onboarding, my spaces, one space, deleting a space) began as an `ISpaces` service in `TaskHive.Spaces.Contracts`. It was implemented in Infrastructure and injected straight into controllers. That left each module's Application project empty. It also meant every new use case grew one service, and controllers depended on that whole service rather than on the one operation they call.

ADR-0001 gives each module Domain, Application, Infrastructure and Contracts projects. Modules reach each other only through Contracts.

## Decision

### Messages and handlers

- **Use cases are commands and queries** dispatched through [Mediator](https://github.com/martinothamar/Mediator) (`Mediator.Abstractions` and `Mediator.SourceGenerator` 3.x, MIT).
- **Messages live in the module's Contracts project:** `ICommand`, `ICommand<T>` and `IQuery<T>` records such as `OnboardCommand` and `FindMySpaceQuery`. They are the module's public API for the host and for other modules, and they carry primitives (`Guid`, `string`), not domain types.
- **Handlers live in the module's Application project,** under `Commands/` and `Queries/`. They're public, because the source generator runs in the host and must see them.
- **Handlers reach the database through an interface Application defines,** such as `ISpacesDbContext` with its `DbSet`s and `SaveChangesAsync`. The module's DbContext in Infrastructure implements it, and the module registers it.
  - Application depends on EF Core and `TaskHive.Persistence`, never on a database provider.
  - Provider-specific error handling uses provider-neutral checks. For example, onboarding re-reads after a failed insert instead of matching SQL error numbers.

### Host

- The host references `Mediator.SourceGenerator` and calls `AddMediator` with `ServiceLifetime.Scoped`, because handlers depend on scoped DbContexts and on `SpaceContext`.
- `Assemblies` lists each module's Contracts and Application assemblies.
- Controllers and MVC filters depend on `ISender` only. They build messages from route values and `ApiControllerBase`'s user properties.

### Adding a module

A module with use cases adds its Contracts and Application assemblies to `Assemblies` in `Program.cs`.

## Alternatives Considered

### Alternative 1: MediatR
- **Pros**: the best-known API.
- **Cons**: since v13 it's under the Reciprocal Public License 1.5 or a commercial license. RPL requires releasing the source of software built on it.
- **Why not**: Mediator offers the same model under MIT, with compile-time dispatch.

### Alternative 2: A hand-rolled dispatcher in SharedKernel
- **Pros**: no dependency.
- **Cons**: registration, pipeline behaviors and diagnostics become ours to build and maintain.
- **Why not**: Mediator's source generator gives all three for free, and reports a message with no handler at build time.

### Alternative 3: Repositories instead of a DbContext interface
- **Pros**: Application has no EF Core dependency.
- **Cons**: a repository method per query shape, and more code for every use case.
- **Why not**: EF Core's `DbSet` and LINQ already are the repository and query abstraction. Keeping the provider out of Application is enough.

### Alternative 4: Handlers in Infrastructure
- **Pros**: the least indirection, with handlers next to the DbContext.
- **Cons**: use cases mix with persistence, and Application stays empty.
- **Why not**: it contradicts ADR-0001's layering.

## Consequences

### Positive
- One small handler per use case, and controllers depend only on `ISender`.
- Cross-cutting concerns (validation, logging, transactions) can later be added once as pipeline behaviors.
- A message without a handler fails the build, not a request.

### Negative
- One more indirection between a controller and its use case.
- Handlers must be public for the source generator.

### Risks
- **Forgetting a module's assemblies in `AddMediator`.** Its messages would have no handler. The generator's diagnostics and the integration tests catch this.
