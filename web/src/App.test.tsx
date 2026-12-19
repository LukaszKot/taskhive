import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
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
const personal = { id: 'space-id', name: 'Personal', role: 'Owner', emoji: null, colour: 'Blue' }
const work = { id: 'work-id', name: 'Work', role: 'Owner', emoji: '🐝', colour: 'Teal' }
const shared = { id: 'shared-id', name: 'Shared', role: 'Member', emoji: null, colour: 'Pink' }
const adaMember = { id: 'ada-member', name: 'Ada Lovelace', email: 'ada@example.test', role: 'Owner', isYou: true }
const bob = { id: 'bob-id', name: 'Bob', email: 'bob@example.test', role: 'Member', isYou: false }
const cy = { id: 'cy-id', name: null, email: 'cy@example.test', role: 'Admin', isYou: false }
const noContent = () => new Response(null, { status: 204 })

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status })
}

function signedInWith(...responses: Response[]) {
  msal.isAuthenticated = true
  msal.instance.acquireTokenSilent.mockResolvedValue({ accessToken: 'token' })
  const fetch = vi.fn()
  for (const response of responses) {
    fetch.mockResolvedValueOnce(response)
  }
  vi.stubGlobal('fetch', fetch)
  return fetch
}

function lastCall(fetch: ReturnType<typeof vi.fn>) {
  const [url, init] = fetch.mock.lastCall as [string, RequestInit]
  return { url, method: init.method, body: init.body ? JSON.parse(init.body as string) : undefined }
}

beforeEach(() => {
  vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test')
  vi.stubEnv('VITE_AUTH_CLIENT_ID', 'web-client-id')
  vi.stubEnv('VITE_AUTH_AUTHORITY', 'https://tenant.ciamlogin.com/tenant-id')
  vi.stubEnv('VITE_API_SCOPE', 'api://api-client-id/access_as_user')
})

afterEach(() => {
  cleanup()
  localStorage.clear()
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

it('lists the spaces in the switcher and selects the first', async () => {
  signedInWith(json({ ...ada, spaces: [personal, work] }))

  render(<App />)

  const switcher = await screen.findByRole('navigation', { name: 'Spaces' })
  expect(within(switcher).getByRole('button', { name: 'Personal' }).getAttribute('aria-pressed')).toBe('true')
  expect(within(switcher).getByRole('button', { name: 'Work' }).textContent).toContain('🐝')
  expect(screen.getByRole('heading', { name: 'Personal' })).toBeDefined()
})

it('switches spaces and remembers the choice', async () => {
  signedInWith(json({ ...ada, spaces: [personal, work] }))

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Work' }))

  expect(screen.getByRole('heading', { name: 'Work' })).toBeDefined()
  expect(screen.getByRole('button', { name: 'Work' }).getAttribute('aria-pressed')).toBe('true')
  expect(localStorage.getItem('taskhive.spaceId')).toBe('work-id')
})

it('opens the remembered space', async () => {
  localStorage.setItem('taskhive.spaceId', 'work-id')
  signedInWith(json({ ...ada, spaces: [personal, work] }))

  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Work' })).toBeDefined()
})

it('creates a space and switches to it', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [personal] }),
    json(work, 201),
    json({ ...ada, spaces: [personal, work] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: '+ Add a Space' }))
  fireEvent.change(screen.getByLabelText('New space name'), { target: { value: 'Work' } })
  fireEvent.click(screen.getByRole('button', { name: 'Create' }))

  expect(await screen.findByRole('heading', { name: 'Work' })).toBeDefined()
  expect(fetch.mock.calls[1][0]).toBe('https://api.example.test/api/v1/spaces')
  expect(fetch.mock.calls[1][1]).toMatchObject({
    method: 'POST',
    headers: { Authorization: 'Bearer token', 'Content-Type': 'application/json' },
  })
  expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ name: 'Work' })
})

it('saves the space settings', async () => {
  const renamed = { ...personal, name: 'Home', emoji: '🏠', colour: 'Green' }
  const fetch = signedInWith(
    json({ ...ada, spaces: [personal] }),
    json(renamed),
    json({ ...ada, spaces: [renamed] }),
  )

  render(<App />)
  fireEvent.change(await screen.findByLabelText('Name'), { target: { value: 'Home' } })
  fireEvent.change(screen.getByLabelText('Emoji'), { target: { value: '🏠' } })
  fireEvent.change(screen.getByLabelText('Colour'), { target: { value: 'Green' } })
  fireEvent.click(screen.getByRole('button', { name: 'Save' }))

  expect(await screen.findByRole('heading', { name: 'Home' })).toBeDefined()
  expect(fetch.mock.calls[1][0]).toBe('https://api.example.test/api/v1/spaces/space-id')
  expect(fetch.mock.calls[1][1].method).toBe('PUT')
  expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ name: 'Home', emoji: '🏠', colour: 'Green' })
})

it('shows the error when saving fails', async () => {
  signedInWith(
    json({ ...ada, spaces: [personal] }),
    json({ title: 'A space avatar must be a single emoji.' }, 400),
  )

  render(<App />)
  fireEvent.change(await screen.findByLabelText('Emoji'), { target: { value: 'AB' } })
  fireEvent.click(screen.getByRole('button', { name: 'Save' }))

  expect((await screen.findByRole('alert')).textContent).toBe('A space avatar must be a single emoji.')
})

it('lets a member leave but not change settings or delete', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [shared, personal] }),
    new Response(null, { status: 204 }),
    json({ ...ada, spaces: [personal] }),
  )

  render(<App />)
  await screen.findByRole('heading', { name: 'Shared' })

  expect(screen.queryByLabelText('Name')).toBeNull()
  expect(screen.queryByRole('button', { name: 'Delete space' })).toBeNull()
  fireEvent.click(screen.getByRole('button', { name: 'Leave space' }))

  expect(await screen.findByRole('heading', { name: 'Personal' })).toBeDefined()
  expect(fetch.mock.calls[1][0]).toBe('https://api.example.test/api/v1/spaces/shared-id/members/me')
  expect(fetch.mock.calls[1][1].method).toBe('DELETE')
})

it('deletes a space only after its name is typed', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [work, personal] }),
    new Response(null, { status: 204 }),
    json({ ...ada, spaces: [personal] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Delete space' }))
  const confirm = screen.getByRole('button', { name: 'Delete' }) as HTMLButtonElement

  expect(confirm.disabled).toBe(true)
  fireEvent.change(screen.getByLabelText('Type Work to confirm'), { target: { value: 'Wor' } })
  expect(confirm.disabled).toBe(true)
  fireEvent.change(screen.getByLabelText('Type Work to confirm'), { target: { value: 'Work' } })
  expect(confirm.disabled).toBe(false)
  fireEvent.click(confirm)

  expect(await screen.findByRole('heading', { name: 'Personal' })).toBeDefined()
  expect(lastCall(fetch).url).toBe('https://api.example.test/api/v1/me')
  expect(fetch.mock.calls[1][0]).toBe('https://api.example.test/api/v1/spaces/work-id')
  expect(fetch.mock.calls[1][1].method).toBe('DELETE')
})

it('shows an empty state when no space is left', async () => {
  signedInWith(
    json({ ...ada, spaces: [work] }),
    json([adaMember]),
    new Response(null, { status: 204 }),
    json({ ...ada, spaces: [] }),
    json({ ...ada, spaces: [] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Leave space' }))

  expect(await screen.findByText('You have no spaces yet.')).toBeDefined()
  expect(screen.getByRole('button', { name: '+ Add a Space' })).toBeDefined()
})

it('lists the members of the space', async () => {
  const fetch = signedInWith(json({ ...ada, spaces: [personal] }), json([adaMember, cy, bob]))

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))

  const members = await screen.findByRole('list', { name: 'Members' })
  expect(within(members).getAllByRole('listitem').map((item) => item.firstChild?.textContent)).toEqual([
    'Ada Lovelace (you) · Owner',
    'cy@example.test · Admin',
    'Bob · Member',
  ])
  expect(lastCall(fetch).url).toBe('https://api.example.test/api/v1/spaces/space-id/members')
})

it('promotes a member to admin and demotes an admin', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [personal] }),
    json([adaMember, cy, bob]),
    noContent(),
    json([adaMember, cy, { ...bob, role: 'Admin' }]),
    json({ ...ada, spaces: [personal] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Make Bob an admin' }))

  expect(await screen.findByRole('button', { name: 'Make Bob a member' })).toBeDefined()
  expect(screen.getByRole('button', { name: 'Make cy@example.test a member' })).toBeDefined()
  expect(fetch.mock.calls[2][0]).toBe('https://api.example.test/api/v1/spaces/space-id/members/bob-id')
  expect(fetch.mock.calls[2][1].method).toBe('PUT')
  expect(JSON.parse(fetch.mock.calls[2][1].body)).toEqual({ role: 'Admin' })
})

it('hands over ownership', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [personal] }),
    json([adaMember, bob]),
    noContent(),
    json([{ ...adaMember, role: 'Admin' }, { ...bob, role: 'Owner' }]),
    json({ ...ada, spaces: [{ ...personal, role: 'Admin' }] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Make Bob owner' }))

  expect(await screen.findByText('Bob · Owner')).toBeDefined()
  expect(JSON.parse(fetch.mock.calls[2][1].body)).toEqual({ role: 'Owner' })
  await vi.waitFor(() => expect(screen.queryByRole('button', { name: 'Delete space' })).toBeNull())
  expect(screen.queryByRole('button', { name: /owner$/ })).toBeNull()
})

it('removes a member', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [personal] }),
    json([adaMember, bob]),
    noContent(),
    json([adaMember]),
    json({ ...ada, spaces: [personal] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Remove Bob' }))

  await vi.waitFor(() => expect(screen.queryByText('Bob · Member')).toBeNull())
  expect(fetch.mock.calls[2][0]).toBe('https://api.example.test/api/v1/spaces/space-id/members/bob-id')
  expect(fetch.mock.calls[2][1].method).toBe('DELETE')
})

it('shows only an admin the controls an admin has', async () => {
  signedInWith(json({ ...ada, spaces: [{ ...personal, role: 'Admin' }] }), json([{ ...adaMember, role: 'Admin' }, { ...cy, role: 'Owner' }, bob]))

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))

  expect(await screen.findByRole('button', { name: 'Remove Bob' })).toBeDefined()
  expect(screen.queryByRole('button', { name: 'Make Bob owner' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Remove cy@example.test' })).toBeNull()
  expect(screen.queryByRole('button', { name: /Ada Lovelace/ })).toBeNull()
})

it('shows a member the members without controls', async () => {
  signedInWith(json({ ...ada, spaces: [shared] }), json([{ ...cy, role: 'Owner' }, { ...adaMember, role: 'Member' }, bob]))

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))

  expect(await screen.findByText('Bob · Member')).toBeDefined()
  expect(screen.queryByRole('button', { name: /^(Make|Remove) / })).toBeNull()
})

it('shows the error when a member change fails', async () => {
  signedInWith(
    json({ ...ada, spaces: [personal] }),
    json([adaMember, bob]),
    json({ title: 'Only the owner and admins can remove members.' }, 403),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Members' }))
  fireEvent.click(await screen.findByRole('button', { name: 'Remove Bob' }))

  expect((await screen.findByRole('alert')).textContent).toBe('Only the owner and admins can remove members.')
})

it('lets the owner name the next owner when leaving', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [work, personal] }),
    json([adaMember, cy, bob]),
    noContent(),
    json({ ...ada, spaces: [personal] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Leave space' }))
  const leave = await screen.findByRole('group', { name: 'Leave space' })
  expect(within(leave).getAllByRole('option').map((option) => option.textContent)).toEqual([
    'Longest-standing admin or member',
    'cy@example.test',
    'Bob',
  ])
  fireEvent.change(within(leave).getByLabelText('Next owner'), { target: { value: 'bob-id' } })
  fireEvent.click(within(leave).getByRole('button', { name: 'Leave' }))

  expect(await screen.findByRole('heading', { name: 'Personal' })).toBeDefined()
  expect(fetch.mock.calls[2][0]).toBe('https://api.example.test/api/v1/spaces/work-id/members/me?successorId=bob-id')
  expect(fetch.mock.calls[2][1].method).toBe('DELETE')
})

it('lets the owner leave with the longest-standing member as the next owner', async () => {
  const fetch = signedInWith(
    json({ ...ada, spaces: [work, personal] }),
    json([adaMember, bob]),
    noContent(),
    json({ ...ada, spaces: [personal] }),
  )

  render(<App />)
  fireEvent.click(await screen.findByRole('button', { name: 'Leave space' }))
  fireEvent.click(within(await screen.findByRole('group', { name: 'Leave space' })).getByRole('button', { name: 'Leave' }))

  expect(await screen.findByRole('heading', { name: 'Personal' })).toBeDefined()
  expect(fetch.mock.calls[2][0]).toBe('https://api.example.test/api/v1/spaces/work-id/members/me')
})
