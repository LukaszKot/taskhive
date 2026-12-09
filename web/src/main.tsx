import { PublicClientApplication } from '@azure/msal-browser'
import { MsalProvider } from '@azure/msal-react'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import App from './App.tsx'
import { authConfig } from './config.ts'

const { clientId, authority } = authConfig()
const msal = new PublicClientApplication({
  auth: { clientId, authority, redirectUri: `${window.location.origin}/` },
})
await msal.initialize()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <MsalProvider instance={msal}>
      <App />
    </MsalProvider>
  </StrictMode>,
)
