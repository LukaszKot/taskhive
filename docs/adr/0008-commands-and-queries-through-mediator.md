# ADR-0008: Commands and queries through Mediator, with handlers in each module's Application layer

**Date**: 2026-12-12
**Status**: accepted (amended 2026-12-13: unit of work, queries and read models, results)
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
- **Handlers reach the database through an interface Application defines,** such as `ISpacesDbContext` with its `DbSet`s. The module's DbContext in Infrastructure implements it, and the module registers it.
  - Application depends on EF Core and `TaskHive.Persistence`, never on a database provider.
  - Application stays provider-neutral. SQL Server error numbers are matched only in the host (see Unit of work).

### Queries and read models (amendment, 2026-12-13)

- **A query handler holds its EF Core query inline,** against `I<Module>DbContext`.
- **A query used in more than one place moves into a provider** in the module's **`TaskHive.<Module>.ReadModels`** project. This is an optional fifth project next to Domain, extending ADR-0001's four.
  - A provider is a class that returns `IQueryable<…>` of a read model, such as `MySpacesProvider.For(externalUserId)` returning `IQueryable<MySpaceReadModel>`. Handlers compose on it (filter, page, materialize) and map read models to Contracts types.
  - ReadModels holds the providers and the read-model types they project to.
  - Providers read through **`I<Module>ReadContext`**, defined in ReadModels: `IQueryable` properties only. The module's DbContext implements it explicitly with `AsNoTracking()`, so a provider can't track or save anything.
  - ReadModels references Domain, SharedKernel and `TaskHive.Persistence`. Application references ReadModels. The module's Infrastructure registers the read context and the providers.
  - `TaskHive.Architecture.Tests` enforces that ReadModels depends on neither Application, Infrastructure nor Contracts.

### Results (amendment, 2026-12-13)

- **A handler whose use case can fail in an expected way returns `Result<T>`** (SharedKernel `Results/`). Examples are "not found", and later things like "validation failed" or "not allowed". A result is either a value or an `Error(ErrorType, Description)`, with implicit conversions from both, so a handler just returns the value or `Error.NotFound(...)`.
- **Handlers that can't fail** keep plain return types: `GetMySpacesQuery` returns a list, and commands without outcomes return `Unit`.
- **`ErrorType` grows with use cases.** It starts with `NotFound` only, and a new kind is added together with the first handler that needs it and its HTTP mapping.
- **Controllers turn a result into a response with `ApiControllerBase.ToActionResult`:** success is 200 with the value, and an error is a ProblemDetails response with the mapped status (`NotFound` is 404).
- **Exceptions stay for the unexpected.** A lost unique-key race is still an exception mapped to 409 (see Unit of work), because no handler can see it coming.

### Chaining results (amendment, 2026-12-17, PA-112)

- **A non-generic `Result`** is for outcomes without a value. Commands such as leaving or deleting a space return it, and controllers answer 204 through `ApiControllerBase.ToNoContentResult`. A `Result<T>` converts implicitly to `Result`.
- **`Result.Combine(...)`** succeeds when every result succeeds. One failure returns that error. Several failures return one error of the first failure's kind, with every description joined, so a client sees all invalid fields at once.
- **`OnSuccess`** runs the next step only on success, and carries the first error through otherwise. Which overload runs depends on what the lambda returns:
  - nothing: a tap, and the result is kept;
  - a value: a map to `Result<TOut>`;
  - a `Result` or `Result<TOut>`: a bind, and that step can fail.
- **`OnSuccessAsync`** runs an async step. It has its own name because a lambda returning `Task<T>` would otherwise bind to the map overload, and the task would never be awaited.
- **Validate everything before changing anything.** `UnitOfWorkBehavior` saves after a failed command too, so an aggregate combines its checks and only then mutates, as `Space.ChangeSettings` does.

### Unit of work (amendment, 2026-12-13)

- **Handlers don't call `SaveChangesAsync`.** `UnitOfWorkBehavior` in the host is a pipeline behavior for **commands only** (`where TMessage : IBaseCommand`). After the handler returns, it saves every `IUnitOfWork` in the request scope.
- `IUnitOfWork` (SharedKernel) is implemented by `SpaceScopedDbContext`, so by every module's DbContext. Each module registers its DbContext as one.
- **Queries never save.**
- Saving happens when the command's `Send` returns, not at the end of the HTTP request. A query sent after a command in the same request, such as `POST /me` returning the caller's spaces, sees the saved data. Work that doesn't come over HTTP, like a future queue consumer, gets the same behavior.
- **Handlers never save, and lost races on a unique key surface as 409 Conflict.** `UniqueConstraintConflictHandler`, an ASP.NET Core `IExceptionHandler` in the host, turns a `DbUpdateException` caused by a unique-index violation (SQL Server errors 2601 and 2627) into **409** with a ProblemDetails body. Other database errors stay 500, so bugs aren't disguised as conflicts.
  - The client decides what a conflict means. For `POST /api/v1/me`, a concurrent first sign-in has already created the profile and space, so the web app re-reads `GET /api/v1/me`.
  - The exception handler runs before CORS in the middleware order, and the conflict response keeps its `Access-Control-Allow-Origin` header, so the browser can read the 409. The integration tests check both.
- **The saves aren't atomic across modules.** If a command changes two modules and the second save fails, the first has already committed. Every command touches one module today. A command that spans modules, or PA-257's outbox, will need a shared transaction, which this behavior is the place for.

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
- Cross-cutting concerns live in pipeline behaviors: saving does already (`UnitOfWorkBehavior`), and validation, logging and transactions can join it.
- A message without a handler fails the build, not a request.

### Negative
- One more indirection between a controller and its use case.
- Handlers must be public for the source generator.

### Risks
- **Forgetting a module's assemblies in `AddMediator`.** Its messages would have no handler. The generator's diagnostics and the integration tests catch this.
