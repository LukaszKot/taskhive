# Infrastructure

One Terraform config, `main/`. It runs only in GitHub Actions (`.github/workflows/terraform.yml`): `fmt -check`, `validate` and `plan` on pull requests that touch `infra/main/**`, and `apply` on push to `main`. It's never initialised, planned or applied locally against real infrastructure.

There's no bootstrap in this repo. The resource group `rg-taskhive`, the `taskhive` state container and the GitHub Actions OIDC identity are created by `platform`'s bootstrap (platform ADR-0007, PA-268). The identity has Contributor and User Access Administrator on `rg-taskhive`, and Storage Blob Data Contributor on its own state container only. Platform's `infra/main` also lets it join the shared Container Apps environment (PA-269).

CI signs in with OIDC and has no client secret. The azurerm provider and the azurerm backend request their own federated token (`ARM_USE_OIDC`), so the Terraform workflow has no `azure/login` step.

## GitHub Actions settings

This repo is public, and so are its Actions logs. Identifiers are therefore **Secrets**, which GitHub masks in logs. Only plain names are **Variables**. No values are committed here.

Copy them from `platform`'s outputs (`terraform output -json apps` in `infra/bootstrap` for the per-app values) into **Settings → Secrets and variables → Actions**:

| Name | Kind | Platform output |
|---|---|---|
| `AZURE_CLIENT_ID` | Secret | bootstrap `apps["taskhive"].github_actions_client_id` |
| `AZURE_TENANT_ID` | Secret | bootstrap `azure_tenant_id` |
| `AZURE_SUBSCRIPTION_ID` | Secret | bootstrap `azure_subscription_id` |
| `TFSTATE_STORAGE_ACCOUNT` | Secret | bootstrap `tfstate_storage_account_name` |
| `CONTAINER_APPS_ENVIRONMENT_ID` | Secret | `infra/main` `container_apps_environment_id` |
| `SQL_SERVER_FQDN` | Secret | `infra/main` `sql_server_fqdn` |
| `AZURE_RESOURCE_GROUP` | Variable | bootstrap `apps["taskhive"].resource_group_name` |
| `TFSTATE_RESOURCE_GROUP` | Variable | bootstrap `tfstate_resource_group_name` |
| `TFSTATE_CONTAINER` | Variable | bootstrap `apps["taskhive"].tfstate_container_name` |
| `SQL_DATABASE_NAME` | Variable | `infra/main` `taskhive_database_name` |

The state key is `main.tfstate`, set in the workflow.

## `infra/main` outputs

| Output | What it is |
|---|---|
| `api_fqdn` | The API's public hostname. |
| `api_identity_client_id` | Client ID of the API's managed identity. Sensitive. |
| `api_identity_principal_id` | Principal ID of the same identity, for role assignments. Sensitive. |
| `migrate_identity_client_id` | Client ID of `id-taskhive-migrate`, the identity the EF Core migrations run as. Sensitive. |
| `migrate_identity_principal_id` | Principal ID of the same identity. Sensitive. |
| `web_default_hostname` | The web app's default hostname on Static Web Apps. |

`api_fqdn` and `web_default_hostname` are visible in the merge-to-main run's `Terraform apply` step log. Sensitive outputs aren't, because the logs are public. To read an identity's client ID, use the portal or:

```sh
az identity show -g rg-taskhive -n id-taskhive-api --query clientId -o tsv
az identity show -g rg-taskhive -n id-taskhive-migrate --query clientId -o tsv
```

Platform's database users step needs both client IDs, as `TASKHIVE_API_CLIENT_ID` and `TASKHIVE_MIGRATE_CLIENT_ID` in platform's GitHub Actions variables.

## Container app

`container_apps.tf` puts the API container app `ca-taskhive-api` into platform's shared environment, in West Europe. It runs under the user-assigned identity `id-taskhive-api`, which lives in `rg-taskhive`'s region. There's no Jobs app (ADR-0001).

- External ingress on port 8080, HTTPS only.
- It scales from 0 to 1 replicas on HTTP traffic. PA-256 adds a Service Bus queue rule.
- `max_replicas` stays at 1 until PA-105 persists the ASP.NET Core Data Protection keys. Until then each replica has its own keys in memory, so a second replica couldn't read what the first one protected.

The app's `ConnectionStrings__TaskHive` points at TaskHive's database on platform's shared SQL server (platform ADR-0005). It uses `Authentication=Active Directory Managed Identity` with `id-taskhive-api`'s client ID, so there's no password. That identity can read and write data only.

## Migration job

`caj-taskhive-migrate` applies the EF Core migrations (ADR-0004). It's a manually triggered job in the same environment and region, running the API image with the argument `migrate` as `id-taskhive-migrate`, the identity in `db_owner`. It has no retries and a 10-minute timeout. CI starts it before every rollout and stops the deploy if it fails. To read a failed run's output, query its console logs in Log Analytics or use `az containerapp job execution list -g rg-taskhive -n caj-taskhive-migrate`.

## Image rollout

Terraform sets only the first image (`:latest`) and then ignores it. On every merge to `main`, the `deploy` job in `.github/workflows/ci.yml` points the migration job, then the app, at the new `sha-<short>` image. The image is a public GHCR package, so no registry credentials are needed.

## Static Web App

`static_web_app.tf` creates `stapp-taskhive`, the React web app's host, on the Free tier in West Europe (ADR-0002). Terraform only creates it; it has no repository link. `.github/workflows/web.yml` builds `web/` and deploys it: to production on merge to `main`, and to a preview environment for each same-repo PR, which it closes when the PR closes.

- CI has no stored deployment token. It signs in with OIDC, reads the token with `az staticwebapp secrets list` and masks it.
- The build gets the API's URL as `VITE_API_BASE_URL`, read from `ca-taskhive-api`'s ingress in the same step.

- Preview environments are on. Free allows 3 at a time.
- Free has no SLA. That's accepted (ADR-0002).
