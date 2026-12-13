import { useMsal, useIsAuthenticated } from '@azure/msal-react'
import { useEffect, useState } from 'react'
import { apiBaseUrl, authConfig } from './config.ts'

interface Me {
  id: string
  name: string | null
  email: string | null
  spaces: { id: string; name: string; role: string }[]
}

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
  const me = useMe()
  return me ? <p>Signed in as {me.name ?? me.email}</p> : null
}

function useMe(): Me | undefined {
  const { instance, accounts } = useMsal()
  const [me, setMe] = useState<Me>()
  const account = accounts[0]

  useEffect(() => {
    let cancelled = false
    void (async () => {
      const { accessToken } = await instance.acquireTokenSilent({
        scopes: [authConfig().apiScope],
        account,
      })
      const headers = { Authorization: `Bearer ${accessToken}` }
      let response = await fetch(`${apiBaseUrl()}/api/v1/me`, { headers })
      if (!response.ok) {
        return
      }
      let me = (await response.json()) as Me
      if (me.spaces.length === 0) {
        response = await fetch(`${apiBaseUrl()}/api/v1/me`, { method: 'POST', headers })
        if (response.status === 409) {
          response = await fetch(`${apiBaseUrl()}/api/v1/me`, { headers })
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
  }, [instance, account])

  return me
}

export default App
