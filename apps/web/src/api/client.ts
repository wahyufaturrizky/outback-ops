import axios, { AxiosError } from 'axios'
import type { Problem } from './types'

/** Empty in development (the Vite proxy forwards /api), the Railway URL in production. */
export const apiBase = (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '')

const TOKEN_KEY = 'outback.token'

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  clear: () => localStorage.removeItem(TOKEN_KEY),
}

export const http = axios.create({ baseURL: `${apiBase}/api`, timeout: 60_000 })

http.interceptors.request.use((config) => {
  const token = tokenStore.get()
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

/** Called when the API says the session is over. The app sets it to sign the person out. */
let onExpired: () => void = () => {}
export const whenSessionExpires = (fn: () => void) => (onExpired = fn)

http.interceptors.response.use(undefined, (error: AxiosError<Problem>) => {
  const signingIn = error.config?.url?.startsWith('/auth/')
  if (error.response?.status === 401 && !signingIn) onExpired()
  return Promise.reject(error)
})

/** The sentence to show a person for any failed call. */
export function messageOf(error: unknown): string {
  if (error instanceof AxiosError) {
    const problem = error.response?.data as Problem | undefined
    if (problem?.detail) return problem.detail
    if (!error.response) return 'The server did not answer. It may be waking up: try again in a few seconds.'
    if (problem?.title) return problem.title
  }
  return 'Something went wrong. Try again.'
}
