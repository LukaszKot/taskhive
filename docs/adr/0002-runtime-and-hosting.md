# ADR-0002: Runtime and hosting: Container Apps API, free-tier SQL, SignalR, Blob, direct push

**Date**: 2026-12-01
**Status**: accepted
**Deciders**: Łukasz Kot (with Claude Code)
**Jira**: PA-99

## Context

TaskHive has one owner and a few collaborators, so it is idle most of the time and should cost close to nothing while idle. It has two offline-first clients, a React web app and a native iPhone app. Both sync with the backend and expect changes from others to appear in real time. Attachments can be up to 200 MB. Reminders and activity reach people as push notifications on iPhone and in browsers.

The portfolio already decides part of this:

- Platform ADR-0004 gives every app a shared Azure Container Apps environment, where apps scale to zero.
- Platform ADR-0005 gives every app a free-tier serverless database on a shared Azure SQL logical server.
- ADR-0001 makes the backend one Api host with no Jobs app. Background work goes through an outbox and Azure Service Bus.

This ADR records the rest of TaskHive's runtime and hosting, as listed in `docs/design-spec.md` (Integrations, sync and non-functional requirements).

## Decision

### API compute

The API is **one container app**, `ca-taskhive-api`, in the shared environment, with `minReplicas = 0`. It scales on HTTP traffic and on Service Bus queue length (ADR-0001). There is no Jobs app. The first request after an idle period waits for a replica to start. The offline-first clients hide this, because people keep working locally and sync catches up.

### Runtime and images

The backend is **.NET 11**. Images go to **GHCR** as `ghcr.io/lukaszkot/taskhive-api`, built by CI on every merge to `main` (PA-102). The repo is public, so its packages are public and GHCR costs nothing.

### Web client

The React web app is hosted on **Azure Static Web Apps (Free)** and deployed separately from the API. It calls the API across origins, so the API's CORS allows the SWA origin.

### Database

TaskHive uses **one free-tier General Purpose serverless database** on the shared logical server (platform ADR-0005). The API connects with its managed identity (Entra-only authentication) and uses EF Core. Every table carries the space ID, a last-changed timestamp and a soft-delete flag, which offline sync needs.

### Real-time channel

**Azure SignalR Service (Free)** holds the live connections to clients, so the API doesn't have to stay up to hold them. The instance belongs to TaskHive and lives in `rg-taskhive`.

- It runs in **Serverless mode**. In Default mode "a client cannot connect without a hub server being connected" ([service modes](https://learn.microsoft.com/en-us/azure/azure-signalr/concept-service-mode)), so a replica would have to stay up.
- Clients get their connection details from a negotiate endpoint on the API. The API sends changes through the service's REST API with the Management SDK.
- The channel only goes from server to clients. Clients write through the REST API, as they would offline, so there are no hub methods and no upstream endpoints.
- The API's managed identity has the **SignalR Service Owner** role on the instance, which Serverless mode needs for both negotiation and the REST API ([roles](https://learn.microsoft.com/en-us/azure/azure-signalr/signalr-concept-authorize-azure-active-directory)). Access keys are not used.
- The Free tier allows 20 concurrent connections and 20,000 messages a day, with no SLA ([limits](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits#azure-signalr-service-limits)). Move to Standard if those limits are reached.

### Attachments

Attachments live in a **private Blob Storage account owned by TaskHive** in `rg-taskhive`, as promptcards does (promptcards ADR-0001).

- The API hands out **short-lived user-delegation SAS links**, signed with its managed identity, so no storage account key is used.
- Clients upload and download directly against Blob Storage. A 200 MB file never passes through the API, and a download doesn't need the API awake once the link has been issued.
- Blob soft delete is on, so deleted attachments can be recovered (spec: Backups).
- The same account holds the ASP.NET Core Data Protection keys, which platform ADR-0004 requires for .NET apps on Container Apps.

### Push notifications

The API sends push **directly**: to **APNs** for iPhone (HTTP/2, token-based authentication with a `.p8` key) and to **Web Push** for browsers (VAPID). The APNs key and the VAPID private key live in Key Vault. Both channels sit behind one sender interface in the Notifications module, so the delivery mechanism can be swapped later. meal-math uses the same approach.

## Alternatives Considered

### Alternative 1: AKS
- **Pros**: Full Kubernetes control and standard tooling. User node pools can scale to zero.
- **Cons**: AKS needs an always-on system node pool, about $180–250 a month before any app runs (platform ADR-0004). It also brings cluster upgrades and maintenance.
- **Why not**: Far too expensive for one user. The portfolio rejected it in platform ADR-0004.

### Alternative 2: Azure Notification Hubs
- **Pros**: One API for APNs and Web Push. It handles device registration, tags and fan-out at scale.
- **Cons**: One more resource and abstraction. The Free tier has no SLA and a limit of 500 active devices per namespace ([pricing](https://azure.microsoft.com/en-us/pricing/details/notification-hubs/)), and paid tiers bill a monthly fee per namespace. TaskHive still has to store device tokens and decide who gets what.
- **Why not**: With two channels and a handful of devices, sending directly is a small amount of code. The sender interface keeps the option open if the scale ever changes.

### Alternative 3: Serve the React app from the API container
- **Pros**: One deployable, one origin, no CORS.
- **Cons**: Opening the web app would need the API awake, so every visit after an idle period waits for a cold start before anything shows. Static files would also go through the API's compute.
- **Why not**: It works against scale to zero. SWA Free serves the static files from a global CDN at no cost, and the app keeps loading while the API sleeps.

### Alternative 4: SignalR in Default mode, or WebSockets held by the API
- **Pros**: The standard ASP.NET Core SignalR programming model, with hub methods in both directions.
- **Cons**: Default mode needs a hub server connected to the service. WebSockets held by the API keep a replica running, since Container Apps scaling counts open connections (platform ADR-0004).
- **Why not**: Either one stops the API from scaling to zero.

### Alternative 5: A SignalR instance shared across the portfolio
- **Pros**: One resource for all apps, provisioned once in `platform`.
- **Cons**: The Free tier isn't limited to one instance; a subscription can have 5 Free units per region, so sharing saves nothing. All apps would split one instance's 20 connections and 20,000 messages a day. SignalR roles apply to the whole resource, not to a hub, so every app's identity could send into every other app's hub.
- **Why not**: No cost gain, and it costs isolation between apps.

### Alternative 6: A Blob Storage account shared across the portfolio
- **Pros**: One resource for all apps.
- **Cons**: Storage bills only per GB and per transaction, so there's nothing to save. CORS, soft delete and lifecycle rules apply to the whole account, so each app's needs would go through `platform`. The permission to create user-delegation keys applies to the whole account, not one container ([Get User Delegation Key](https://learn.microsoft.com/en-us/rest/api/storageservices/get-user-delegation-key)), so each app could sign links to the others' files. Costs could no longer be read per resource group.
- **Why not**: No cost gain, and it costs isolation between apps.

### Alternative 7: Azure Container Registry instead of GHCR
- **Pros**: Lives in Azure next to the container app. Pulls can use a managed identity.
- **Cons**: Every ACR tier bills a daily fee, even when idle.
- **Why not**: GHCR is free for public images, and the repo is public anyway.

## Consequences

### Positive
- At current usage TaskHive costs close to nothing while idle. The API scales to zero, the database is free within its allowance, and SignalR Free, SWA Free and GHCR cost nothing. Blob Storage bills only for what is stored.
- No passwords, account keys or access keys anywhere. SQL, Blob, SignalR and Key Vault are all reached with the API's managed identity.
- Large attachments and the web app's static files never use the API's compute.
- TaskHive owns its SignalR instance and storage account, so their settings and limits don't affect other apps.

### Negative
- **Cold starts stack up.** After an idle period, the first request waits for a replica to start. If the database has also paused (after 15 minutes of inactivity, platform ADR-0005), it waits for the database to resume as well. The offline-first clients hide most of this, but negotiating the real-time connection also waits.
- **No SLA** on SignalR Free, SWA Free or the free database. That's accepted for one user.
- **Serverless SignalR changes the programming model.** The API uses the Management SDK instead of hub classes, and clients only receive on the channel.
- **Direct push is TaskHive's own code.** It covers token handling, expired device tokens and retries, which Notification Hubs would otherwise handle.

### Risks
- **SignalR Free limits.** 20 concurrent connections covers the owner and a few collaborators on two clients each, but not much more. Mitigation: watch the connection and message metrics, and move to Standard if they are reached.
- **APNs needs an Apple Developer account.** Without it there is no `.p8` key and no iPhone push. The account is created in PA-78 (under meal-math), and TaskHive will need its own bundle ID registered with push.
- **Web Push doesn't reach iPhone in Safari** unless the web app was added to the Home Screen. The native iPhone app covers iPhone, so this is accepted.
- **SAS links are bearer tokens.** Anyone with a link can use it until it expires. Mitigation: keep link lifetimes to minutes, and scope each link to one blob with only the permission it needs. A user-delegation key is valid for at most seven days in any case.
