import { useMsal, useIsAuthenticated } from '@azure/msal-react'
import { useCallback, useEffect, useState } from 'react'
import { apiBaseUrl, authConfig } from './config.ts'
import { type Api, type Space, SpacePanel, SpaceSwitcher } from './Spaces.tsx'

interface Me {
  id: string
  name: string | null
  email: string | null
  spaces: Space[]
}

const selectedSpaceKey = 'taskhive.spaceId'

function App() {
  const { instance } = useMsal()
  const isAuthenticated = useIsAuthenticated()

  return (
    <main>
      <h1>TaskHive</h1>
      {isAuthenticated ? (
        <>
          <SignedInUser />
          <button onClick={() => instance.logoutRedirect()}>Sign out</button>
        </>
      ) : (
        <button onClick={() => instance.loginRedirect({ scopes: [authConfig().apiScope] })}>
          Sign in
        </button>
      )}
    </main>
  )
}

function SignedInUser() {
  const api = useApi()
  const [version, setVersion] = useState(0)
  const me = useMe(api, version)
  const [selectedId, setSelectedId] = useState(() => localStorage.getItem(selectedSpaceKey) ?? undefined)

  if (!me) {
    return null
  }

  const select = (id: string) => {
    localStorage.setItem(selectedSpaceKey, id)
    setSelectedId(id)
  }
  const reload = (selectId?: string) => {
    if (selectId) {
      select(selectId)
    }
    setVersion((v) => v + 1)
  }
  const selected = me.spaces.find((space) => space.id === selectedId) ?? me.spaces[0]

  return (
    <>
      <p>Signed in as {me.name ?? me.email}</p>
      <SpaceSwitcher
        spaces={me.spaces}
        selectedId={selected?.id}
        onSelect={select}
        api={api}
        onChanged={reload}
      />
      {selected ? (
        <SpacePanel space={selected} api={api} onChanged={reload} />
      ) : (
        <p>You have no spaces yet.</p>
      )}
    </>
  )
}

function useApi(): Api {
  const { instance, accounts } = useMsal()
  const account = accounts[0]

  return useCallback(
    async (path, method, body) => {
      const { accessToken } = await instance.acquireTokenSilent({
        scopes: [authConfig().apiScope],
        account,
      })
      const headers: Record<string, string> = { Authorization: `Bearer ${accessToken}` }
      const init: RequestInit = { headers }
      if (method) {
        init.method = method
      }
      if (body !== undefined) {
        headers['Content-Type'] = 'application/json'
        init.body = JSON.stringify(body)
      }
      return fetch(`${apiBaseUrl()}${path}`, init)
    },
    [instance, account],
  )
}

function useMe(api: Api, version: number): Me | undefined {
  const [me, setMe] = useState<Me>()

  useEffect(() => {
    let cancelled = false
    void (async () => {
      let response = await api('/api/v1/me')
      if (!response.ok) {
        return
      }
      let me = (await response.json()) as Me
      if (me.spaces.length === 0) {
        response = await api('/api/v1/me', 'POST')
        if (response.status === 409) {
          response = await api('/api/v1/me')
        }
        if (!response.ok) {
          return
        }
        me = (await response.json()) as Me
      }
      if (!cancelled) {
        setMe(me)
      }
    })()
    return () => {
      cancelled = true
    }
  }, [api, version])

  return me
}

export default App
