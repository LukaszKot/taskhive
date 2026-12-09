// Set at build time: CI reads the API's URL from Azure, and local dev reads
// it from web/.env.local.
export function apiBaseUrl(): string {
  return required('VITE_API_BASE_URL')
}

// The SPA's registration in the External ID tenant (ADR-0006), set at build
// time from GitHub Variables, and locally from web/.env.local.
export function authConfig() {
  return {
    clientId: required('VITE_AUTH_CLIENT_ID'),
    authority: required('VITE_AUTH_AUTHORITY'),
    apiScope: required('VITE_API_SCOPE'),
  }
}

function required(name: keyof ImportMetaEnv): string {
  const value = import.meta.env[name]
  if (!value) {
    throw new Error(`${name} is not set.`)
  }
  return value
}
