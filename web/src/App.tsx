import { useMsal, useIsAuthenticated } from '@azure/msal-react'
import { useEffect, useState } from 'react'
import { apiBaseUrl, authConfig } from './config.ts'

interface Me {
  id: string
  name: string | null
  email: string | null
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
      const response = await fetch(`${apiBaseUrl()}/api/v1/me`, {
        headers: { Authorization: `Bearer ${accessToken}` },
      })
      if (response.ok && !cancelled) {
        setMe((await response.json()) as Me)
      }
    })()
    return () => {
      cancelled = true
    }
  }, [instance, account])

  return me
}

export default App
