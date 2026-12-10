# ADR-0004: EF Core migrations run as a manual Container Apps job before each rollout

**Date**: 2026-12-06
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-104

## Context

TaskHive's database is a free-tier database on platform's shared SQL server (ADR-0002, platform ADR-0005). The server uses Entra-only authentication, and its firewall lets in Azure-hosted callers and the owner's IP, not GitHub-hosted runners. Platform ADR-0005 says migrations run inside Azure.

PA-104 asks for EF Core migrations to run in CI before deploy, with a failed migration stopping the deploy. ADR-0001 rules out a separate Jobs app for background work.

## Decision

- **A manually triggered Container Apps job, `caj-taskhive-migrate`**, runs the migrations in the shared environment. It runs the API image with the argument `migrate`. `Program.cs` then applies every module's migrations (`DatabaseMigrator`) and exits. An exception exits non-zero, which fails the execution.
- **CI starts it before the rollout.** The `deploy` job in `.github/workflows/ci.yml` points the job at the new `sha-` image, starts it and waits. It updates the API only if the execution succeeds. Otherwise the step fails and the old revision keeps serving. The job doesn't retry (`replica_retry_limit = 0`) and times out after 10 minutes.
- **Two identities.** The job runs as `id-taskhive-migrate`, which is in `db_owner`. Platform's users script grants that one role, because no migration can grant itself its first. The API runs as `id-taskhive-api`. Platform creates its user but no roles. The first migration adds it to `db_datareader` and `db_datawriter`, so the running API can't change the schema.
- **Each module owns a DbContext, a schema and a migrations history table in that schema** (Habits: `habits`, `habits.__EFMigrationsHistory`). `DatabaseMigrator` lists them in order.
- The API never migrates at startup.

This isn't the Jobs app ADR-0001 rejected. That was a second deployable for background work, either always running or on timers. This job uses the same image, has no trigger of its own and runs only while CI deploys. Between deploys it costs nothing.

## Alternatives Considered

### Alternative 1: Migrate at API startup
- **Pros**: no job and no CI step.
- **Cons**: the new revision is already rolled out when the migration runs, so a failure doesn't stop the deploy. Every replica start would also check migrations, and the API identity would need DDL rights.
- **Why not**: it fails PA-104's requirement that a failed migration stops the deploy.

### Alternative 2: Run an EF bundle from the GitHub runner
- **Pros**: migration output lands directly in the CI log.
- **Cons**: the runner has to be let through the server firewall for the run, and TaskHive's CI service principal would need DDL rights in the database. Platform ADR-0005 says migrations run inside Azure.
- **Why not**: it widens both network and database access for no gain at this scale.

## Consequences

### Positive
- A failed migration leaves production on the old revision and the old schema.
- The API's identity can read and write data but not change the schema.
- One image: the job always runs exactly the code it's about to deploy.

### Negative
- Migration output lives in the job's logs (Log Analytics), not in the CI log. CI reports only the execution's status.
- Deploys wait for the job to start. That includes the free database resuming if it's paused, which can take tens of seconds.

### Risks
- **The old revision runs against the new schema** between the migration and the rollout, and permanently if the rollout fails. Migrations must stay backward compatible with the running API: add first, then remove in a later release.
- **The first deploy after an infra change can race the Terraform apply.** Both workflows start on the same merge. If `deploy` runs before the job exists, re-run it once the apply has finished.
- **A paused database can take about a minute to resume** (PA-487). The serverless free-tier database auto-pauses, and the first connection after a pause wakes it. On 2026-12-09 a resume took about 60 s. SqlClient's default 15 s connect timeout expired first, and EF Core doesn't retry that timeout, so the migrate job failed and stopped the deploy. The API therefore raises the `TaskHive` connection string's `Connect Timeout` to at least 60 s at startup, for the API and `migrate` alike. EF's retry on failure still covers error 40613 ("database not currently available"), which a resume can return first.
