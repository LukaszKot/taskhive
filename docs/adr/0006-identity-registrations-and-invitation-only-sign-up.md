# ADR-0006: Identity: External ID app registrations in Terraform, invitation-only sign-up, JWT bearer API

**Date**: 2026-12-09
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-107

## Context

TaskHive signs people in through the shared Entra External ID tenant that platform creates (platform ADR-0002). Each app registers itself in that tenant, and platform only outputs the tenant ID, name and authority.

TaskHive needs three registrations:

- the API, which exposes a scope;
- the React SPA;
- the iPhone app, a public client.

It also needs a user flow, because External ID shows sign-in pages only for apps linked to one.

People join TaskHive only through an invitation to a space (design spec: Spaces and invitations). Open self-service sign-up must be off. The invitation flow itself is PA-113.

Before this ticket, nothing could manage the External ID tenant from CI. Platform's CI identity lives in the workforce tenant and has no rights in the External ID tenant.

## Decision

### Registrations are Terraform in `infra/main`

- `infra/main/identity.tf` holds the three applications, their service principals, the API scope and the user flow.
- A second identity, `taskhive-github-actions-identity`, lives inside the External ID tenant. It is created by hand once and documented in `infra/README.md`. It has:
  - federated credentials for this repo's `main` and pull requests;
  - Graph application permissions, with admin consent:
    - `Application.ReadWrite.OwnedBy` for the registrations;
    - `Application.Read.All` to look up Microsoft Graph's service principal;
    - `DelegatedPermissionGrant.ReadWrite.All` for the admin consent below;
    - `EventListener.ReadWrite.All` for the user flow.
- The `azuread` and `msgraph` providers sign in as that identity. `azurerm` keeps the workforce identity.

### The registrations

| App | Type | Redirect URIs | Notes |
|---|---|---|---|
| `taskhive-api` | Web API | none | Scope `access_as_user`, v2 access tokens, identifier URI `api://<client-id>`. |
| `taskhive-web` | SPA | `https://<Static Web App hostname>`, `http://localhost:5173` | Pre-authorised for the API scope. |
| `taskhive-ios` | Public client | `msauth.com.lukaszkot.taskhive://auth` | Pre-authorised for the API scope. |

**Consent is granted by Terraform.** External ID users can't consent to apps themselves:

- The web and iOS apps are pre-authorised for the API scope.
- An admin grant for all users covers Graph `openid` and `offline_access`. It's made through Graph directly (`msgraph_resource`), because azuread's grant resource needs `Directory.ReadWrite.All`.

**PR preview environments have no sign-in.** SPA redirect URIs can't use wildcards, and adding each preview URL would need write rights in the tenant from PR runs.

### Sign-up is invitation-only

- The user flow `taskhive` (email with password, linked to `taskhive-web` and `taskhive-ios`) is created with `isSignUpAllowed = false`. Until PA-113, only accounts that already exist in the tenant can sign in.
- **PA-113 turns sign-up back on behind a custom authentication extension** on the `OnAttributeCollectionSubmit` event:
  - The extension calls a TaskHive API endpoint with the email being registered.
  - It blocks the sign-up unless that email has a pending, unexpired invitation.
  - This keeps External ID's own sign-up pages (email verification, password, later Google and Apple) without letting strangers in.
- **The user flow is shared with nothing else.** Platform ADR-0002 shares the tenant, not the flow, so the other portfolio apps keep their own sign-up rules.

### The API validates JWTs itself

The API uses `Microsoft.AspNetCore.Authentication.JwtBearer`, not Microsoft.Identity.Web:

- `Authentication:Authority` is `https://<tenant name>.ciamlogin.com/<tenant id>/v2.0`, and signing keys come from its OpenID metadata.
- `Authentication:Audience` is the API's client ID. Tokens for any other audience get 401.
- Every endpoint under `/api/v1` requires an authenticated user with the `access_as_user` scope (403 without it).
- The first endpoint is `GET /api/v1/me`, which returns the caller's `oid`, name and email from the token.

Integration tests point the API container at a mock OpenID provider (`ghcr.io/navikt/mock-oauth2-server`) in Docker, so they need no tenant.

### Configuration

| Value | Where it comes from |
|---|---|
| Tenant ID, authority | Platform outputs, copied to the GitHub Variables `EXTERNAL_ID_TENANT_ID` and `EXTERNAL_ID_AUTHORITY`. |
| CI identity's client ID | The GitHub Secret `EXTERNAL_ID_CI_CLIENT_ID`, like the other CI identity IDs. |
| API audience, CORS origin | Set on the container app by Terraform from the resources it creates. |
| SPA client ID, API scope | Terraform outputs, copied to the GitHub Variables `AUTH_WEB_CLIENT_ID` and `AUTH_API_SCOPE` for the web build. |

The tenant ID, authority and SPA client ID ship in the web app's JavaScript anyway, so they're Variables, not Secrets.

## Alternatives Considered

### Alternative 1: Register the apps by hand
- **Pros**: no second CI identity and no Graph permissions to grant.
- **Cons**: changes aren't reviewed, and they drift from what the repo describes.
- **Why not**: the rest of the infrastructure is code, reviewed in PRs.

### Alternative 2: Platform's Terraform owns every app's registrations
- **Pros**: one identity with rights in the tenant.
- **Cons**: app-specific content in platform, and every TaskHive auth change needs a platform PR.
- **Why not**: it contradicts platform ADR-0002.

### Alternative 3: The API creates invited users through Graph
- **Pros**: sign-up stays off for good, so there's no extension endpoint to secure.
- **Cons**: the API needs `User.ReadWrite.All` in the tenant, the invitee can't choose a password on External ID's page, and Google or Apple sign-up needs account linking.
- **Why not**: broader rights and a worse first sign-in.

### Alternative 4: Leave sign-up open and refuse uninvited users in the API
- **Pros**: the least work.
- **Cons**: anyone can create an account in the shared tenant.
- **Why not**: it fails PA-107's acceptance criterion.

### Alternative 5: Microsoft.Identity.Web
- **Pros**: less configuration for Entra tokens.
- **Cons**: an extra dependency for what JwtBearer does with two settings. It is also harder to point at a mock provider in tests.
- **Why not**: no feature it adds is needed yet.

## Consequences

### Positive
- All of TaskHive's identity setup is reviewed in PRs and planned in CI.
- The API trusts only tokens issued for it, and the tests check that against a real token issuer in Docker.
- Invitation-only sign-up is enforced by the tenant, not only by the app.

### Negative
- A one-time manual step in the External ID tenant (the CI identity and admin consent), documented in `infra/README.md`.
- PR previews can't be signed into. Sign-in is tested on localhost and in production.
- The SPA client ID and API scope are copied from Terraform outputs to GitHub Variables after the first apply.

### Risks
- **`OnAttributeCollectionSubmit` and social sign-up.** PA-113 must confirm the event fires for Google and Apple sign-ups before adding them as identity providers. If it doesn't, those providers stay off.
- **Changing the linked apps.** The user flow takes its linked apps at creation. Changing them later may need the flow replaced, so do it in its own PR.
- **`msgraph` provider maturity.** `microsoft/msgraph` is pre-1.0. The flow is a single generic `msgraph_resource`, so a breaking change is contained.
