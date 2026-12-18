import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { http, tokenStore } from '@/api/client'
import type { Session, User } from '@/api/types'

/**
 * The signed-in person. This is the only state kept in Pinia: everything that comes from the server
 * lives in TanStack Query's cache.
 */
export const useSession = defineStore('session', () => {
  const user = ref<User | null>(null)
  const ready = ref(false)

  const signedIn = computed(() => user.value !== null)
  const can = (permission: string) => user.value?.permissions.includes(permission) ?? false

  function start(session: Session) {
    tokenStore.set(session.token)
    user.value = session.user
  }

  /** Restores the session from a saved token when the app opens. */
  async function restore() {
    if (tokenStore.get()) {
      try {
        user.value = (await http.get<User>('/auth/me')).data
      } catch {
        tokenStore.clear()
      }
    }
    ready.value = true
  }

  /** Reloads the person, for example after an admin changed their role. */
  async function refresh() {
    if (tokenStore.get()) user.value = (await http.get<User>('/auth/me')).data
  }

  async function login(email: string, password: string) {
    start((await http.post<Session>('/auth/login', { email, password })).data)
  }

  async function register(name: string, email: string, password: string) {
    start((await http.post<Session>('/auth/register', { name, email, password })).data)
  }

  async function microsoft(idToken: string) {
    start((await http.post<Session>('/auth/microsoft', { idToken })).data)
  }

  function logout() {
    tokenStore.clear()
    user.value = null
  }

  return { user, ready, signedIn, can, restore, refresh, login, register, microsoft, logout }
})

/** Permission names, as the API defines them in Common/Permissions.cs. */
export const P = {
  acknowledgeAlarms: 'alarms:acknowledge',
  raiseWorkOrder: 'workorders:raise',
  requestPermit: 'permits:request',
  reportIncident: 'incidents:report',
  manageUsers: 'users:manage',
  viewAudit: 'audit:view',
} as const
