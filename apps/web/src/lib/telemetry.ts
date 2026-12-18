import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr'
import { ref, shallowReactive } from 'vue'
import { apiBase, http, tokenStore } from '@/api/client'
import type { Reading } from '@/api/types'

const HISTORY = 60

/** The latest reading per well, and the last two minutes of readings for the sparklines. */
export const latest = shallowReactive(new Map<string, Reading>())
export const history = shallowReactive(new Map<string, Reading[]>())
export const live = ref<'connecting' | 'live' | 'polling' | 'off'>('off')

let connection: HubConnection | null = null
let poller: number | undefined

function take(readings: Reading[]) {
  for (const r of readings) {
    latest.set(r.wellId, r)
    const list = [...(history.get(r.wellId) ?? []), r]
    history.set(r.wellId, list.length > HISTORY ? list.slice(-HISTORY) : list)
  }
}

/** Connects to the API's SignalR hub. Falls back to polling if WebSockets are blocked or the hub is down. */
export async function startTelemetry() {
  if (connection) return
  live.value = 'connecting'
  connection = new HubConnectionBuilder()
    .withUrl(`${apiBase}/hubs/telemetry`, { accessTokenFactory: () => tokenStore.get() ?? '' })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build()
  connection.on('readings', take)
  connection.onreconnecting(() => (live.value = 'connecting'))
  connection.onreconnected(() => (live.value = 'live'))
  connection.onclose(() => poll())
  try {
    await connection.start()
    live.value = 'live'
  } catch {
    poll()
  }
}

function poll() {
  if (poller || !connection) return
  live.value = 'polling'
  const tick = async () => {
    try {
      take((await http.get<Reading[]>('/telemetry')).data)
    } catch {
      /* the next tick tries again */
    }
  }
  tick()
  poller = window.setInterval(tick, 5000)
}

export async function stopTelemetry() {
  window.clearInterval(poller)
  poller = undefined
  const c = connection
  connection = null
  if (c && c.state !== HubConnectionState.Disconnected) await c.stop()
  latest.clear()
  history.clear()
  live.value = 'off'
}
