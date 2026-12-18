import { createApp } from 'vue'
import { createPinia } from 'pinia'
import type { AxiosError } from 'axios'
import { QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import '@fontsource/barlow/400.css'
import '@fontsource/barlow/500.css'
import '@fontsource/barlow/600.css'
import '@fontsource/barlow-condensed/500.css'
import '@fontsource/barlow-condensed/600.css'
import '@fontsource/barlow-condensed/700.css'
import vuetify from './plugins/vuetify'
import { router } from './router'
import { whenSessionExpires } from './api/client'
import { useSession } from './stores/session'
import { stopTelemetry } from './lib/telemetry'
import App from './App.vue'
import './styles.css'

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 20_000,
      refetchOnWindowFocus: true,
      // A 4xx will not fix itself; a sleeping API container (no response yet) or a 5xx might.
      retry: (count, error) => {
        const status = (error as AxiosError).response?.status
        return count < 3 && (status === undefined || status >= 500)
      },
    },
  },
})

const app = createApp(App).use(createPinia()).use(router).use(vuetify).use(VueQueryPlugin, { queryClient })

whenSessionExpires(() => {
  useSession().logout()
  stopTelemetry()
  queryClient.clear()
  router.push({ name: 'login', query: { expired: '1' } })
})

app.mount('#app')
