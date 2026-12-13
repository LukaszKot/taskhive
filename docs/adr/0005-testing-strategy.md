# ADR-0005: Testing strategy: domain unit tests, architecture tests, one integration tests project, UI tests, E2E

**Date**: 2026-12-08
**Status**: accepted; the unit-test location amendment of 2026-12-13 is proposed
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-356

## Context

TaskHive is a modular monolith (ADR-0001) with a React web app and a native iPhone app (ADR-0003). It ships as one API image, which also runs migrations as the `migrate` job (ADR-0004). PromptCards should test the same way (PA-265), and this ADR is the template for it.

What exists today:

- `tests/TaskHive.Architecture.Tests` checks module boundaries with NetArchTest.
- `tests/TaskHive.IntegrationTests` (PA-104, which folded in the former `TaskHive.Api.Tests`) has two kinds of test:
  - Testcontainers tests build the API image from its Dockerfile and run `migrate` against SQL Server in Docker.
  - Four tests host the API in process with `WebApplicationFactory`: health, the Data Protection application name, EF pending model changes, and the managed-identity SQL authentication provider.
- There are no unit test projects yet. The Habits domain has no code.
- `web/` has Vitest tests with Testing Library on jsdom, run by `web.yml`. There is no iOS app yet.

The in-process tests run the API's code, not the image that ships. They miss anything the Dockerfile, the image's runtime or its configuration gets wrong.

## Decision

Five layers. Each one has one place in the repo and one job.

### 1. Unit tests

- One project per module, `src/Modules/<Module>/TaskHive.<Module>.UnitTests`, next to the module's other projects (first: `TaskHive.Spaces.UnitTests`). *Amended 2026-12-13 (proposed): this was `tests/TaskHive.<Module>.UnitTests`. Module tests now live with their module; `tests/` keeps only the cross-module projects, `TaskHive.Architecture.Tests` and `TaskHive.IntegrationTests`. `.dockerignore` keeps unit test projects out of the API image's build context.*
- Each one tests that module's Domain only, entirely in memory: no database, no host, no Docker.
- The first ticket that adds domain code to a module creates its project.

### 2. Architecture tests

- The existing `TaskHive.Architecture.Tests` checks the boundaries between modules and layers. It stays as it is.
- Every new module project is referenced from it, as its header comment requires.

### 3. Integration tests

`tests/TaskHive.IntegrationTests` stays the only integration tests project. It covers cross-cutting concerns and the API end to end:

- The API runs as its image in Docker, built from `src/Hosts/TaskHive.Api/Dockerfile`.
- The image's `migrate` runs against SQL Server in Docker before the API starts, the same way `caj-taskhive-migrate` runs in Azure.
- Tests make real HTTP calls to the API container, so each request goes through the services to a real database.

Testcontainers starts and stops everything, so `dotnet test` needs only Docker.

**All four `WebApplicationFactory` tests move to the API in Docker.** The project then drops `Microsoft.AspNetCore.Mvc.Testing` and its reference to `TaskHive.Api`, so its tests can see the API only from outside. Each test moves like this:

| Test now | In Docker |
|---|---|
| Health returns 200 | `GET /health` on the API container. |
| SQL managed-identity provider is registered | Run the image with an `Authentication=Active Directory Managed Identity` connection string. The test asserts it fails because it can't reach an identity endpoint, not because the provider is missing. |
| EF model has no pending changes | `migrate` fails with a non-zero exit code when a module's model has changes without a migration. An integration test asserts that, and every other test gets the check for free, since migrate runs first. |
| Data Protection application name is `TaskHive` | Two API containers share one key ring. Something one protects must be readable by the other. This needs an endpoint that uses Data Protection, and there isn't one yet. |

The Data Protection check can't be seen from outside until such an endpoint exists. Until then the setting has no test. The first ticket that adds auth cookies or antiforgery adds the test with it.

The move is a follow-up ticket, not part of this ADR.

### 4. UI tests

- UI tests use only each platform's own test libraries, and they don't talk to a real backend.
- The web app keeps Vitest with Testing Library on jsdom.
- The iOS app uses XCTest or Swift Testing for its SwiftUI views.

### 5. E2E tests

Everything runs end to end, the way a user sees it:

- **Web:** Playwright against the full stack in Docker: SQL Server, `migrate`, the API image, and the built web app.
- **iOS:** XCUITest in the simulator.

### When each layer runs

| Layer | Runs on | Where | Cost |
|---|---|---|---|
| 1–3 | Every PR and push to main | `ci.yml`, `dotnet test` on `ubuntu-latest` | Free. Docker is on the runner. |
| 4, web | Every PR touching `web/` | `web.yml` | Free, seconds. |
| 4, iOS | Every PR touching the iOS app | A new iOS workflow on `macos-latest` | Free. |
| 5, web | Every PR | A new job on `ubuntu-latest` | Free. It adds a few minutes: building the image, starting SQL Server and installing a browser. |
| 5, iOS | Not on PRs (see below) | | |

**Cost:** the repo is public, and standard GitHub-hosted runners, including `macos-latest`, are free for public repositories. Only wall-clock time is spent.

**iOS E2E on PRs isn't feasible as things stand:**

- The macOS runners have no Docker. The runner images ship none, and Apple's Virtualization Framework rules out the nested virtualization it would need.
- SQL Server doesn't run natively on macOS.
- So the stack can't run next to the simulator, and a Linux job's containers can't be reached from a macOS job.

What to do instead is decided in the iOS epic and recorded by updating this ADR. The options are a shared test backend in Azure (a cost) or running against one only on main or nightly.

## Alternatives Considered

### Alternative 1: Keep the in-process `WebApplicationFactory` tests
- **Pros**: fast, and they can inspect DI and configuration directly.
- **Cons**: they test the API's code, not the image that ships. The Dockerfile, the image's runtime and its configuration aren't covered.
- **Why not**: integration tests are there to catch what only breaks once deployed.

### Alternative 2: Unit, integration and UI test projects per module
- **Pros**: each module's tests sit together.
- **Cons**: three or more test projects per module, each starting its own Docker stack for integration tests.
- **Why not**: too many projects and too many stacks at this size. Cross-cutting concerns don't belong to one module anyway.

### Alternative 3: iOS E2E against production
- **Pros**: no extra infrastructure.
- **Cons**: test data ends up in production, and tests depend on what's deployed rather than on the PR.
- **Why not**: E2E tests must not write to production.

## Consequences

### Positive
- Integration and E2E tests run the image that ships, so a broken Dockerfile or image fails a PR, not a deploy.
- Domain tests stay fast. They need neither Docker nor a host.
- PromptCards (PA-265) can take this ADR as it is, changing only the names.

### Negative
- `dotnet test` needs Docker locally (Colima on macOS). It's slower than in-process tests, because the image builds before the tests run.
- The pending-model check moves into `migrate`, which is a small product change.
- The Data Protection application name has no test until an endpoint depends on it.

### Risks
- **Slower PRs as tests grow.** The Docker stack should be started once per test run and shared, with a fresh database per test class, as `SqlServerFixture` does now.
- **iOS E2E stays manual until decided.** iOS regressions that only show up end to end won't be caught on PRs until then.
