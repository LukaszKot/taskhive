import { cleanup, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import App from './App.tsx'

const msal = vi.hoisted(() => ({
  isAuthenticated: false,
  instance: {
    loginRedirect: vi.fn(),
    logoutRedirect: vi.fn(),
    acquireTokenSilent: vi.fn(),
  },
  accounts: [{ homeAccountId: 'ada' }],
}))

vi.mock('@azure/msal-react', () => ({
  useIsAuthenticated: () => msal.isAuthenticated,
  useMsal: () => ({ instance: msal.instance, accounts: msal.accounts }),
}))

const ada = { id: 'ada-id', name: 'Ada Lovelace', email: 'ada@example.test' }
const personal = { id: 'space-id', name: 'Personal', role: 'Owner' }

beforeEach(() => {
  vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test')
  vi.stubEnv('VITE_AUTH_CLIENT_ID', 'web-client-id')
  vi.stubEnv('VITE_AUTH_AUTHORITY', 'https://tenant.ciamlogin.com/tenant-id')
  vi.stubEnv('VITE_API_SCOPE', 'api://api-client-id/access_as_user')
})

afterEach(() => {
  cleanup()
  msal.isAuthenticated = false
  vi.clearAllMocks()
  vi.unstubAllEnvs()
  vi.unstubAllGlobals()
})

it('renders the app title', () => {
  render(<App />)

  expect(screen.getByRole('heading', { name: 'TaskHive' })).toBeDefined()
})

it('signs in with the API scope', () => {
  render(<App />)

  fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

  expect(msal.instance.loginRedirect).toHaveBeenCalledWith({
    scopes: ['api://api-client-id/access_as_user'],
  })
})

it('shows the signed-in user from the API', async () => {
  msal.isAuthenticated = true
  msal.instance.acquireTokenSilent.mockResolvedValue({ accessToken: 'token' })
  const fetch = vi.fn().mockResolvedValue(
    new Response(JSON.stringify({ ...ada, spaces: [personal] })),
  )
  vi.stubGlobal('fetch', fetch)

  render(<App />)

  expect(await screen.findByText('Signed in as Ada Lovelace')).toBeDefined()
  expect(msal.instance.acquireTokenSilent).toHaveBeenCalledWith({
    scopes: ['api://api-client-id/access_as_user'],
    account: msal.accounts[0],
  })
  expect(fetch).toHaveBeenCalledWith('https://api.example.test/api/v1/me', {
    headers: { Authorization: 'Bearer token' },
  })
})

it('creates the personal space when the user has none', async () => {
  msal.isAuthenticated = true
  msal.instance.acquireTokenSilent.mockResolvedValue({ accessToken: 'token' })
  const fetch = vi
    .fn()
    .mockResolvedValueOnce(new Response(JSON.stringify({ ...ada, spaces: [] })))
    .mockResolvedValueOnce(new Response(JSON.stringify({ ...ada, spaces: [personal] })))
  vi.stubGlobal('fetch', fetch)

  render(<App />)

  expect(await screen.findByText('Signed in as Ada Lovelace')).toBeDefined()
  expect(fetch).toHaveBeenCalledTimes(2)
  expect(fetch).toHaveBeenLastCalledWith('https://api.example.test/api/v1/me', {
    method: 'POST',
    headers: { Authorization: 'Bearer token' },
  })
})

it('reads the space created by a concurrent sign-in when creating it conflicts', async () => {
  msal.isAuthenticated = true
  msal.instance.acquireTokenSilent.mockResolvedValue({ accessToken: 'token' })
  const fetch = vi
    .fn()
    .mockResolvedValueOnce(new Response(JSON.stringify({ ...ada, spaces: [] })))
    .mockResolvedValueOnce(new Response(null, { status: 409 }))
    .mockResolvedValueOnce(new Response(JSON.stringify({ ...ada, spaces: [personal] })))
  vi.stubGlobal('fetch', fetch)

  render(<App />)

  expect(await screen.findByText('Signed in as Ada Lovelace')).toBeDefined()
  expect(fetch).toHaveBeenCalledTimes(3)
  expect(fetch).toHaveBeenLastCalledWith('https://api.example.test/api/v1/me', {
    headers: { Authorization: 'Bearer token' },
  })
})

it('does not create a space when the user has one', async () => {
  msal.isAuthenticated = true
  msal.instance.acquireTokenSilent.mockResolvedValue({ accessToken: 'token' })
  const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify({ ...ada, spaces: [personal] })))
  vi.stubGlobal('fetch', fetch)

  render(<App />)

  expect(await screen.findByText('Signed in as Ada Lovelace')).toBeDefined()
  expect(fetch).toHaveBeenCalledTimes(1)
})

it('signs out', () => {
  msal.isAuthenticated = true
  msal.instance.acquireTokenSilent.mockReturnValue(new Promise(() => {}))

  render(<App />)

  fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))

  expect(msal.instance.logoutRedirect).toHaveBeenCalled()
})
