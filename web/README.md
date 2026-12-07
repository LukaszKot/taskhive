# TaskHive web

The React web app (ADR-0002). It's built with Vite and hosted on Azure Static Web Apps (`infra/README.md`).

Needs Node 26 (`.nvmrc`).

```sh
npm ci
npm run dev    # local dev server
npm test       # Vitest
npm run lint   # oxlint
npm run build  # type-check and build to dist/
```

## Configuration

The API base URL comes from `VITE_API_BASE_URL` at build time, never from code. For local dev, put it in `web/.env.local`, which git ignores. For example, for the API running locally on Kestrel's default port:

```sh
VITE_API_BASE_URL=http://localhost:5000
```

In CI, `.github/workflows/web.yml` reads the API's URL from its container app in Azure.

## Deployment

`.github/workflows/web.yml` lints, tests and builds on every PR that touches `web/`. It deploys to production on merge to `main`, and to a preview environment for each same-repo PR, which it closes when the PR closes.
