import type { AuthConfig } from '@/api/types'

/**
 * Opens Microsoft's sign-in popup and returns the ID token. MSAL is loaded only when someone presses the button,
 * so it never weighs on the sign-in page.
 */
export async function signInWithMicrosoft(config: AuthConfig): Promise<string> {
  const { createStandardPublicClientApplication } = await import('@azure/msal-browser')
  const msal = await createStandardPublicClientApplication({
    auth: {
      clientId: config.microsoftClientId!,
      authority: `https://login.microsoftonline.com/${config.microsoftTenant ?? 'common'}`,
      redirectUri: `${location.origin}/auth-redirect.html`,
    },
    cache: { cacheLocation: 'sessionStorage' },
  })
  const result = await msal.loginPopup({ scopes: ['openid', 'profile', 'email'], prompt: 'select_account' })
  return result.idToken
}
