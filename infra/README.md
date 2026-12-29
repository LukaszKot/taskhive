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
| `EXTERNAL_ID_CI_CLIENT_ID` | Secret | None: `taskhive-github-actions-identity`'s client ID, see [External ID tenant](#external-id-tenant) |
| `KEY_VAULT_SECRETS_OFFICER_OBJECT_ID` | Secret | None: your user's object ID in the workforce tenant, see [Key Vault](#key-vault) |
| `EXTERNAL_ID_TENANT_ID` | Variable | `infra/main` `external_id_tenant_id` |
| `EXTERNAL_ID_AUTHORITY` | Variable | `infra/main` `external_id_authority` |
| `AUTH_WEB_CLIENT_ID` | Variable | This repo's `infra/main` `web_client_id`, after its first apply |
| `AUTH_API_SCOPE` | Variable | This repo's `infra/main` `api_scope`, after its first apply |

The External ID values are Variables, not Secrets: the web app's JavaScript carries them anyway (ADR-0006).

Terraform shortens long resource IDs in its `Still modifying...` lines and keeps only the first 23 characters of the subscription ID, which no longer match the Secret. The workflow therefore masks that prefix too. When you upgrade Terraform, check that it still cuts IDs at the same place.

Don't use the `azurerm_client_config` data source. Terraform logs its ID, which holds the client, object, subscription and tenant IDs in base64, and masking misses most of an encoded value. Pass the ID you need from a Secret instead, as `azure_tenant_id` does.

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
| `api_client_id` | Client ID of `taskhive-api` in the External ID tenant, the API's token audience. |
| `api_scope` | The scope the clients request, `api://<api client ID>/access_as_user`. |
| `web_client_id` | Client ID of `taskhive-web`. |
| `ios_client_id` | Client ID of `taskhive-ios`, for PA-155. |
| `service_bus_namespace` | The Service Bus namespace's name, `sbns-taskhive`. |
| `service_bus_queue` | The background-work queue's name, `background-work`. |
| `key_vault_name` | The Key Vault's name. |
| `key_vault_uri` | The Key Vault's URI. |
| `storage_account_name` | The storage account's name. |
| `signalr_hostname` | The SignalR Service's hostname. |

`api_fqdn`, `web_default_hostname` and the External ID outputs are visible in the merge-to-main run's `Terraform apply` step log. Sensitive outputs aren't, because the logs are public. To read an identity's client ID, use the portal or:

```sh
az identity show -g rg-taskhive -n id-taskhive-api --query clientId -o tsv
az identity show -g rg-taskhive -n id-taskhive-migrate --query clientId -o tsv
```

Platform's database users step needs both client IDs, as `TASKHIVE_API_CLIENT_ID` and `TASKHIVE_MIGRATE_CLIENT_ID` in platform's GitHub Actions variables.

## External ID tenant

`identity.tf` registers TaskHive in platform's shared External ID tenant (ADR-0006):

- `taskhive-api`, which exposes the scope `access_as_user`;
- `taskhive-web`, the SPA, with redirect URIs for the Static Web App's production hostname and `http://localhost:5173/`;
- `taskhive-ios`, a public client with `msauth.com.lukaszkot.taskhive://auth`;
- the user flow `taskhive`: email with password, and sign-up off (invitation only, PA-113).

PR previews can't sign in, since SPA redirect URIs can't use wildcards.

The `azuread` and `msgraph` providers sign in to that tenant as `taskhive-github-actions-identity`, not as the workforce identity above. Create it by hand once, as a tenant admin in the External ID tenant, before the first plan that includes `identity.tf`:

1. Register the app `taskhive-github-actions-identity` (single tenant, no redirect URI, no secret).
2. Add two federated credentials (issuer `https://token.actions.githubusercontent.com`, audience `api://AzureADTokenExchange`), with the same subjects as the workforce identity's in platform's bootstrap:
   - `repo:LukaszKot@<owner id>/taskhive@<repo id>:ref:refs/heads/main`
   - `repo:LukaszKot@<owner id>/taskhive@<repo id>:pull_request`
3. Under **API permissions**, add these Microsoft Graph application permissions, then **Grant admin consent**:
   - `Application.ReadWrite.OwnedBy`
   - `Application.Read.All`
   - `DelegatedPermissionGrant.ReadWrite.All`
   - `EventListener.ReadWrite.All`
4. Set its client ID as the `EXTERNAL_ID_CI_CLIENT_ID` secret, and platform's External ID outputs as the `EXTERNAL_ID_TENANT_ID` and `EXTERNAL_ID_AUTHORITY` variables.

After the first apply, copy the `web_client_id` and `api_scope` outputs to the `AUTH_WEB_CLIENT_ID` and `AUTH_API_SCOPE` variables, then re-run the web workflow on `main`.

For local sign-in, put the same values in `web/.env.local` as `VITE_AUTH_CLIENT_ID`, `VITE_AUTH_AUTHORITY` (`<authority><tenant id>`) and `VITE_API_SCOPE`.

## Container app

`container_apps.tf` puts the API container app `ca-taskhive-api` into platform's shared environment, in West Europe. It runs under the user-assigned identity `id-taskhive-api`, which lives in `rg-taskhive`'s region. There's no Jobs app (ADR-0001).

- External ingress on port 8080, HTTPS only.
- It scales from 0 to 1 replicas on HTTP traffic or on messages in the Service Bus queue (see [Service Bus](#service-bus)).
- `max_replicas` is 1 because one replica is enough for current usage. Replicas would share the persisted Data Protection keys (see [Storage account](#storage-account)), so it can be raised when load needs it. With more than one, every replica sweeps the outbox and sends duplicates, which the inbox makes safe (ADR-0013).

The app's `ConnectionStrings__TaskHive` points at TaskHive's database on platform's shared SQL server (platform ADR-0005). It uses `Authentication=Active Directory Managed Identity` with `id-taskhive-api`'s client ID, so there's no password. That identity can read and write data only.

It validates access tokens from the External ID tenant (ADR-0006). `Authentication__Authority` and `Authentication__Audience` (`taskhive-api`'s client ID) are set from `identity.tf`, and `Cors__AllowedOrigins__0` allows the Static Web App's production origin.

`ServiceBus__FullyQualifiedNamespace` and `ServiceBus__QueueName` point the API at the background-work queue. `AZURE_CLIENT_ID` is `id-taskhive-api`'s client ID, which the API's Service Bus client authenticates with (ADR-0013).

`DataProtection__BlobUri` and `DataProtection__KeyIdentifier` tell the API where to persist its Data Protection key ring and which key wraps it. Without `DataProtection__BlobUri` the keys stay in memory, as in local runs, tests and the migration job. `SignalR__Endpoint` is the SignalR Service's address, for PA-110.

## Key Vault

`key_vault.tf` creates `kv-taskhive-<suffix>`. Names that must be globally unique end in the first 6 characters of a hash of the resource group's ID.

- **RBAC only.** `id-taskhive-api` has Key Vault Secrets User on the vault, so it can read secrets but not change them.
- **Secret values are set outside Terraform**, so they never reach its state. The user in `KEY_VAULT_SECRETS_OFFICER_OBJECT_ID` has Key Vault Secrets Officer for this. Get the ID with `az ad signed-in-user show --query id -o tsv`.
- **The key `data-protection`** wraps the Data Protection key ring. The API has Key Vault Crypto Service Encryption User on this key only, which allows read, wrap and unwrap.
- The key is an `azapi_resource`, because that creates it through Azure Resource Manager, where CI's Contributor role is enough. `azurerm_key_vault_key` would need CI to have a data-plane role on the vault. Azure Resource Manager can only create a key, not change one or add a version, so any later change to the key is made another way.
- **Purge protection is on** and can't be turned off. Without the key, the key ring can't be read.

## Storage account

`storage.tf` creates `sttaskhive<suffix>` with two private containers: `attachments` (PA-126) and `data-protection`, which holds the key ring in `keys.xml`.

- **No account keys.** Shared key authorization is off, so the only SAS links that work are user-delegation ones. For that, `id-taskhive-api` has Storage Blob Delegator on the account, and Storage Blob Data Contributor on each container.
- The provider sets `storage_use_azuread` and turns off `data_plane_available`, because its default storage calls use an account key.
- **Soft delete** keeps deleted blobs and containers for 30 days.

## SignalR Service

`signalr.tf` creates `sigr-taskhive-<suffix>` in West Europe, next to the app: Free tier, Serverless mode (ADR-0002). Access keys are off. `id-taskhive-api` has SignalR Service Owner, which Serverless negotiation and the REST API need.

## Service Bus

`service_bus.tf` creates the namespace `sbns-taskhive` and the queue `background-work` for the API's background work (ADR-0001). The namespace is in West Europe, next to the app.

- **Basic tier.** It has queues and scheduled messages, which is all the outbox needs, and no base charge: it's billed per operation. Topics, sessions, transactions and duplicate detection aren't available, and aren't needed: consumers tolerate duplicates (PA-257).
- **No keys.** SAS authentication is off, so there are no connection strings. `id-taskhive-api` has Azure Service Bus Data Sender and Data Receiver on the queue only.
- **Scale rule.** `ca-taskhive-api` has a KEDA `azure-servicebus` rule on the queue, alongside the HTTP rule, authenticated as `id-taskhive-api`. KEDA polls every 30 seconds, so any active message wakes the app from 0 within about that time. A scheduled message only counts once its time comes and it becomes active. The app's revision depends on the role assignments, so it isn't created before the identity can read the queue.

## Migration job

`caj-taskhive-migrate` applies the EF Core migrations (ADR-0004). It's a manually triggered job in the same environment and region, running the API image with the argument `migrate` as `id-taskhive-migrate`, the identity in `db_owner`. It has no retries and a 10-minute timeout. CI starts it before every rollout and stops the deploy if it fails. To read a failed run's output, query its console logs in Log Analytics or use `az containerapp job execution list -g rg-taskhive -n caj-taskhive-migrate`.

## Image rollout

Terraform sets only the first image (`:latest`) and then ignores it. On every merge to `main`, the `deploy` job in `.github/workflows/ci.yml` points the migration job, then the app, at the new `sha-<short>` image. The image is a public GHCR package, so no registry credentials are needed.

## Static Web App

`static_web_app.tf` creates `stapp-taskhive`, the React web app's host, on the Free tier in West Europe (ADR-0002). Terraform only creates it; it has no repository link. `.github/workflows/web.yml` builds `web/` and deploys it: to production on merge to `main`, and to a preview environment for each same-repo PR, which it closes when the PR closes.

- CI has no stored deployment token. It signs in with OIDC, reads the token with `az staticwebapp secrets list` and masks it.
- The build gets the API's URL as `VITE_API_BASE_URL`, read from `ca-taskhive-api`'s ingress in the same step.
- It gets the sign-in settings `VITE_AUTH_CLIENT_ID`, `VITE_AUTH_AUTHORITY` and `VITE_API_SCOPE` from the variables above.

- Preview environments are on. Free allows 3 at a time.
- Free has no SLA. That's accepted (ADR-0002).
