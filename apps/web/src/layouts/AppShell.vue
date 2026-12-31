<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef } from 'vue'
import { useRouter } from 'vue-router'
import { useDisplay, useTheme } from 'vuetify'
import { useQueryClient } from '@tanstack/vue-query'
import {
  mdiViewDashboardOutline, mdiOil, mdiWrenchOutline, mdiClipboardCheckOutline, mdiShieldAlertOutline, mdiLeaf,
  mdiAccountKeyOutline, mdiWeatherNight, mdiWhiteBalanceSunny, mdiLogout, mdiRefresh, mdiMenu,
} from '@mdi/js'
import { useSession, P } from '@/stores/session'
import { live, startTelemetry, stopTelemetry } from '@/lib/telemetry'
import AssistantPanel from '@/components/AssistantPanel.vue'
import SiteFooter from '@/components/SiteFooter.vue'

const session = useSession()
const router = useRouter()
const theme = useTheme()
const queryClient = useQueryClient()
const { mdAndUp } = useDisplay()
const drawer = ref(mdAndUp.value)
const rail = ref(false)

const menu = computed(() => [
  { title: 'Operations', icon: mdiViewDashboardOutline, to: '/' },
  { title: 'Wells', icon: mdiOil, to: '/wells' },
  { title: 'Work orders', icon: mdiWrenchOutline, to: '/work-orders' },
  { title: 'Permits to work', icon: mdiClipboardCheckOutline, to: '/permits' },
  { title: 'HSE', icon: mdiShieldAlertOutline, to: '/hse' },
  { title: 'Emissions', icon: mdiLeaf, to: '/emissions' },
  ...(session.can(P.manageUsers) || session.can(P.viewAudit) ? [{ title: 'Users & roles', icon: mdiAccountKeyOutline, to: '/admin' }] : []),
])

const initials = computed(() => session.user?.name.split(' ').map((w) => w[0]).join('').slice(0, 2) ?? '')
const liveLabel = computed(() => ({ live: 'Live', polling: 'Polling', connecting: 'Connecting', off: 'Offline' })[live.value])
const liveColour = computed(() => ({ live: 'success', polling: 'warning', connecting: 'warning', off: 'grey' })[live.value])

function toggleTheme() {
  const next = theme.current.value.dark ? 'outback' : 'outbackNight'
  theme.change(next)
  localStorage.setItem('theme', next)
}

async function refreshRole() {
  await session.refresh()
  queryClient.invalidateQueries()
}

async function logout() {
  await stopTelemetry()
  session.logout()
  queryClient.clear()
  router.push({ name: 'login' })
}

/** Small 3D pictures for the menu. Until they are drawn, and without WebGL, the menu shows its line icons. */
const pictures = shallowRef<Record<string, string>>({})
onMounted(() => {
  startTelemetry()
  setTimeout(async () => {
    try {
      pictures.value = (await import('@/scenes/menu-icons')).drawMenuIcons()
    } catch (error) {
      console.warn('The 3D menu pictures could not be drawn.', error)
    }
  }, 300)
})
onBeforeUnmount(stopTelemetry)
</script>

<template>
  <v-navigation-drawer v-model="drawer" :rail="rail && mdAndUp" color="primary" class="nav" :permanent="mdAndUp" width="248">
    <div class="brand" @click="rail = !rail">
      <img src="/favicon.svg" alt="" width="34" height="34" />
      <span v-if="!rail || !mdAndUp">Outback Ops</span>
    </div>
    <v-list nav density="comfortable" class="px-2">
      <v-list-item v-for="m in menu" :key="m.to" :to="m.to" :title="m.title" :exact="m.to === '/'" rounded="lg" active-class="nav-active">
        <template #prepend>
          <span class="cube">
            <img v-if="pictures[m.to]" :src="pictures[m.to]" alt="" width="34" height="34" />
            <v-icon v-else :icon="m.icon" />
          </span>
        </template>
      </v-list-item>
    </v-list>
    <template #append>
      <div v-if="!rail || !mdAndUp" class="field-note">
        Demo data · four fictional fields in real Australian basins
      </div>
    </template>
  </v-navigation-drawer>

  <v-app-bar flat border="b" density="comfortable" color="surface">
    <v-app-bar-nav-icon v-if="!mdAndUp" :icon="mdiMenu" @click="drawer = !drawer" />
    <v-app-bar-title class="text-title-large display">{{ $route.meta.title }}</v-app-bar-title>
    <v-chip :color="liveColour" variant="tonal" size="small" class="mr-2 live-chip">
      <span class="pulse" :class="live" /> {{ liveLabel }} telemetry
    </v-chip>
    <v-btn icon variant="text" :aria-label="theme.current.value.dark ? 'Light theme' : 'Dark theme'" @click="toggleTheme">
      <v-icon :icon="theme.current.value.dark ? mdiWhiteBalanceSunny : mdiWeatherNight" />
    </v-btn>
    <v-menu location="bottom end">
      <template #activator="{ props }">
        <v-btn v-bind="props" variant="text" class="mr-2 px-2" height="44">
          <v-avatar color="secondary" size="32" class="mr-sm-2"><span class="text-body-small font-weight-bold">{{ initials }}</span></v-avatar>
          <span class="d-none d-sm-flex flex-column align-start text-left lh">
            <strong>{{ session.user?.name }}</strong>
            <small class="muted">{{ session.user?.roleLabel }}</small>
          </span>
        </v-btn>
      </template>
      <v-card min-width="280">
        <v-card-text>
          <div class="text-title-medium font-weight-bold">{{ session.user?.name }}</div>
          <div class="muted text-body-medium">{{ session.user?.email }}</div>
          <v-chip class="mt-2" size="small" color="primary" variant="tonal">{{ session.user?.roleLabel }}</v-chip>
          <div class="text-body-small muted mt-3">What you can do</div>
          <div class="d-flex flex-wrap ga-1 mt-1">
            <v-chip v-for="p in session.user?.permissions" :key="p" size="x-small" variant="outlined">{{ p }}</v-chip>
          </div>
        </v-card-text>
        <v-divider />
        <v-list density="compact">
          <v-list-item :prepend-icon="mdiRefresh" title="Reload my role" subtitle="After an admin changes it" @click="refreshRole" />
          <v-list-item :prepend-icon="mdiLogout" title="Sign out" @click="logout" />
        </v-list>
      </v-card>
    </v-menu>
  </v-app-bar>

  <v-main class="main">
    <div class="content">
      <router-view v-slot="{ Component, route }">
        <transition name="page" mode="out-in">
          <component :is="Component" :key="route.path" />
        </transition>
      </router-view>
    </div>
    <SiteFooter class="credit" />
  </v-main>
  <AssistantPanel />
</template>

<style scoped>
/* Keeps the footer at the bottom of the window on short pages. */
.main {
  display: flex;
  flex-direction: column;
}
.content {
  flex: 1 0 auto;
}
.nav {
  background-image: linear-gradient(180deg, #0e3b4f 0%, #0a2a39 70%, #3a1d12 140%) !important;
}
.brand {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 18px 16px 14px;
  font: 700 1.45rem var(--display);
  color: #fff;
  cursor: pointer;
  white-space: nowrap;
}
.brand img {
  border-radius: 9px;
  box-shadow: 0 0 0 1px #ffffff33;
}
:deep(.nav-active) {
  background: #ffffff1f;
  color: #fff !important;
  box-shadow: inset 3px 0 0 #f26b1d;
}
/* The sidebar is dark in both themes, so its text is always light. */
.nav :deep(.v-list-item) {
  color: #fff;
}
.cube {
  display: grid;
  place-items: center;
  flex: none;
  width: 34px;
  height: 34px;
  margin: 0 14px 0 -5px;
  transition: transform 0.45s cubic-bezier(0.2, 0.9, 0.3, 1.3);
}
.v-list-item:hover /* The sidebar is dark in both themes, so its text is always light. */
.nav :deep(.v-list-item) {
  color: #fff;
}
.cube {
  transform: perspective(160px) rotateY(-24deg) rotateX(10deg) scale(1.18);
}
:deep(.nav-active) .cube,
.nav-active /* The sidebar is dark in both themes, so its text is always light. */
.nav :deep(.v-list-item) {
  color: #fff;
}
.cube {
  transform: perspective(160px) rotateY(16deg) scale(1.14);
}
.field-note {
  margin: 12px 16px 18px;
  padding: 10px 12px;
  border-radius: 10px;
  background: #ffffff12;
  color: #e9dcc8;
  font-size: 0.78rem;
  line-height: 1.35;
}
.lh {
  line-height: 1.15;
}
.lh small {
  font-size: 0.75rem;
}
.pulse {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: currentColor;
  margin-right: 6px;
}
/* A lit ball, with a ring that circles it in space. */
.pulse.live {
  position: relative;
  background: radial-gradient(circle at 32% 28%, #ffffffd0, transparent 45%), currentColor;
}
.pulse.live::after {
  content: '';
  position: absolute;
  inset: -4px;
  border: 1.5px solid currentColor;
  border-radius: 50%;
  animation: orbit 2.4s linear infinite;
}
@keyframes orbit {
  from { transform: perspective(60px) rotateZ(-20deg) rotateX(72deg) rotateY(0); }
  to { transform: perspective(60px) rotateZ(-20deg) rotateX(72deg) rotateY(360deg); }
}
@media (max-width: 600px) {
  .live-chip { display: none; }
  /* Room for the floating assistant button, which would cover the link. */
  .main .credit { padding-bottom: 92px; }
}
</style>
