// Set at build time: CI reads the API's URL from Azure, and local dev reads
// it from web/.env.local.
export function apiBaseUrl(): string {
  const url = import.meta.env.VITE_API_BASE_URL
  if (!url) {
    throw new Error('VITE_API_BASE_URL is not set.')
  }
  return url
}
