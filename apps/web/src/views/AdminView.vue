<script setup lang="ts">
import { computed, ref } from 'vue'
import { mdiMicrosoft, mdiMagnify } from '@mdi/js'
import { useAssistantUsage, useAudit, useRoles, useSetRole, useUsers } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { Role, UserRow } from '@/api/types'
import { useSession, P } from '@/stores/session'
import { PageHeader } from '@/components/ui'
import { ago, dateTime, num } from '@/lib/format'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { podiums } from '@/scenes/state'

const session = useSession()
const canManage = computed(() => session.can(P.manageUsers))
const tab = ref(canManage.value ? 'users' : 'audit')
const users = useUsers()
const roles = useRoles()
const audit = useAudit()
const setRole = useSetRole()
const search = ref('')
const saved = ref('')

const headers = [
  { title: 'Person', key: 'name' },
  { title: 'Role', key: 'role', width: 260 },
  { title: 'Last sign-in', key: 'lastSignInAt' },
]

function change(user: UserRow, role: Role) {
  saved.value = ''
  setRole.mutate({ id: user.id, role }, { onSuccess: (u) => (saved.value = `${u.name} is now a ${u.roleLabel.toLowerCase()}. It applies on their next click.`) })
}

/** The assistant's usage, for admins: cost, speed and outcome. Loaded only when the tab opens. */
const usageDays = ref(7)
const usage = useAssistantUsage(usageDays, () => canManage.value && tab.value === 'assistant')
const outcomes: Record<string, { label: string; color: string }> = {
  Model: { label: 'Written by the model', color: 'primary' },
  Lookup: { label: 'From data or a guide', color: 'secondary' },
  ReadOnly: { label: 'Refused: asked to act', color: 'warning' },
  NotFound: { label: 'Nothing found', color: 'error' },
}
const outcome = (o: string) => outcomes[o] ?? { label: o, color: 'default' }
const seconds = (ms: number) => `${num(ms / 1000, 1)} s`

/** A role-by-permission grid, so the access model can be read at a glance. */
const permissions = computed(() => [...new Set((roles.data.value ?? []).flatMap((r) => r.permissions))])

const loadScene = () => import('@/scenes/access')
const scene = computed(() => podiums(roles.data.value ?? [], users.data.value))
const signs = computed<Sign[]>(() => (roles.data.value ?? []).map((r, i) => {
  const people = scene.value[i]?.people
  return { id: r.role, text: people == null ? r.label : `${r.label} · ${people}` }
}))
</script>

<template>
  <div class="page">
    <PageHeader title="Users & roles" subtitle="Who can do what. Every change is in the audit log." />

    <ScenePanel v-if="roles.data.value?.length && !(canManage && users.isPending.value)" class="mb-4" title="Who holds the keys" :load="loadScene" :state="scene" :signs="signs" pickable :height="300"
                :note="`The higher the podium, the more a role may do. ${canManage ? 'The people on top have that role, 7 at most.' : 'One figure stands for each role.'} Click for the access model, drag to turn.`"
                @pick="tab = 'matrix'" />

    <v-tabs v-model="tab" color="secondary" class="mb-4">
      <v-tab v-if="canManage" value="users">People</v-tab>
      <v-tab value="matrix">Access model</v-tab>
      <v-tab value="audit">Audit log</v-tab>
      <v-tab v-if="canManage" value="assistant">Assistant usage</v-tab>
    </v-tabs>

    <v-window v-model="tab">
      <v-window-item v-if="canManage" value="users">
        <v-alert v-if="setRole.error.value" type="error" variant="tonal" density="compact" class="mb-3">{{ messageOf(setRole.error.value) }}</v-alert>
        <v-alert v-if="saved" type="success" variant="tonal" density="compact" class="mb-3" closable @click:close="saved = ''">{{ saved }}</v-alert>
        <v-card>
          <div class="pa-4"><v-text-field v-model="search" :prepend-inner-icon="mdiMagnify" label="Search people" hide-details style="max-width: 360px" /></div>
          <v-data-table :headers="headers" :items="users.data.value ?? []" :search="search" :loading="users.isPending.value">
            <template #[`item.name`]="{ item }">
              <div class="d-flex align-center ga-3 py-2">
                <v-avatar :color="item.role === 'Viewer' ? 'warning' : 'primary'" size="34"><span class="text-body-small font-weight-bold">{{ item.name.split(' ').map((w) => w[0]).join('').slice(0, 2) }}</span></v-avatar>
                <div>
                  <strong>{{ item.name }}</strong>
                  <v-icon v-if="item.microsoft" :icon="mdiMicrosoft" size="14" class="ml-1" title="Signs in with Microsoft" />
                  <v-chip v-if="item.role === 'Viewer'" size="x-small" color="warning" class="ml-2" label>Needs a role</v-chip>
                  <div class="muted text-body-small">{{ item.email }}</div>
                </div>
              </div>
            </template>
            <template #[`item.role`]="{ item }">
              <v-select :model-value="item.role" :items="(roles.data.value ?? []).map((r) => ({ title: r.label, value: r.role }))" density="compact" hide-details
                        :disabled="item.id === session.user?.id || setRole.isPending.value" @update:model-value="(r: Role) => change(item, r)" />
            </template>
            <template #[`item.lastSignInAt`]="{ item }">{{ item.lastSignInAt ? ago(item.lastSignInAt) : 'Never' }}</template>
          </v-data-table>
        </v-card>
      </v-window-item>

      <v-window-item value="matrix">
        <v-card>
          <v-table density="comfortable">
            <thead>
              <tr><th>Permission</th><th v-for="r in roles.data.value" :key="r.role" class="text-center">{{ r.label }}</th></tr>
            </thead>
            <tbody>
              <tr v-for="p in permissions" :key="p">
                <td><code>{{ p }}</code></td>
                <td v-for="r in roles.data.value" :key="r.role" class="text-center">
                  <span v-if="r.permissions.includes(p)" class="tick">●</span><span v-else class="muted">·</span>
                </td>
              </tr>
            </tbody>
          </v-table>
          <v-card-text class="muted text-body-medium">
            Endpoints check a permission, never a role. Admins manage people but cannot approve field work, and nobody approves a work order or permit they raised.
          </v-card-text>
        </v-card>
      </v-window-item>

      <v-window-item value="audit">
        <v-card>
          <v-table density="comfortable">
            <thead><tr><th>When</th><th>Who</th><th>What</th><th>Record</th><th>Note</th></tr></thead>
            <tbody>
              <tr v-for="a in audit.data.value" :key="a.id">
                <td class="text-no-wrap">{{ dateTime(a.at) }}</td>
                <td class="text-no-wrap">{{ a.actorName }}</td>
                <td class="text-capitalize">{{ a.action }}</td>
                <td><v-chip size="x-small" label>{{ a.entityType }}</v-chip></td>
                <td class="muted">{{ a.note }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-card>
      </v-window-item>

      <v-window-item v-if="canManage" value="assistant">
        <div class="d-flex align-center flex-wrap ga-3 mb-4">
          <span class="muted text-body-medium">Every question is logged with its outcome, model, tools, tokens and time, but not its words.</span>
          <v-spacer />
          <v-btn-toggle v-model="usageDays" mandatory density="compact" variant="outlined" color="secondary" divided>
            <v-btn :value="1">24 h</v-btn>
            <v-btn :value="7">7 days</v-btn>
            <v-btn :value="30">30 days</v-btn>
          </v-btn-toggle>
        </div>
        <v-alert v-if="usage.error.value" type="error" variant="tonal" density="compact" class="mb-3">{{ messageOf(usage.error.value) }}</v-alert>
        <v-progress-linear v-if="usage.isPending.value" indeterminate color="secondary" class="mb-3" />
        <template v-if="usage.data.value">
          <v-alert v-if="usage.data.value.runs === 0" type="info" variant="tonal" density="compact">
            No questions in this period. Ask the assistant something, then come back.
          </v-alert>
          <template v-else>
            <div class="usage-tiles mb-4">
              <v-card class="pa-4"><div class="muted text-body-small">Questions</div><div class="usage-value">{{ num(usage.data.value.runs) }}</div></v-card>
              <v-card class="pa-4"><div class="muted text-body-small">Tokens in / out</div><div class="usage-value">{{ num(usage.data.value.inputTokens) }} <small>/ {{ num(usage.data.value.outputTokens) }}</small></div></v-card>
              <v-card class="pa-4"><div class="muted text-body-small">Median answer time</div><div class="usage-value">{{ seconds(usage.data.value.medianMs) }}</div></v-card>
              <v-card class="pa-4"><div class="muted text-body-small">Slowest answer</div><div class="usage-value">{{ seconds(usage.data.value.slowestMs) }}</div></v-card>
            </div>
            <v-card class="mb-4">
              <v-card-title class="text-title-medium">By outcome</v-card-title>
              <v-table density="comfortable">
                <thead><tr><th>Outcome</th><th class="text-end">Questions</th><th class="text-end">Model calls, avg</th><th class="text-end">Tokens in, avg</th><th class="text-end">Tokens out, avg</th><th class="text-end">Median</th><th class="text-end">Slowest</th></tr></thead>
                <tbody>
                  <tr v-for="o in usage.data.value.outcomes" :key="o.outcome">
                    <td><v-chip :color="outcome(o.outcome).color" size="small" variant="tonal" label>{{ outcome(o.outcome).label }}</v-chip></td>
                    <td class="text-end">{{ num(o.runs) }}</td>
                    <td class="text-end">{{ num(o.modelCalls, 1) }}</td>
                    <td class="text-end">{{ num(o.inputTokens) }}</td>
                    <td class="text-end">{{ num(o.outputTokens) }}</td>
                    <td class="text-end">{{ seconds(o.medianMs) }}</td>
                    <td class="text-end">{{ seconds(o.slowestMs) }}</td>
                  </tr>
                </tbody>
              </v-table>
            </v-card>
            <v-card class="mb-4">
              <v-card-title class="text-title-medium">Tools the model called</v-card-title>
              <v-card-text>
                <span v-if="!usage.data.value.tools.length" class="muted">None in this period.</span>
                <v-chip v-for="t in usage.data.value.tools" :key="t.tool" size="small" label class="mr-2 mb-2"><code>{{ t.tool }}</code>&nbsp;× {{ t.calls }}</v-chip>
              </v-card-text>
            </v-card>
            <v-card>
              <v-card-title class="text-title-medium">Latest 20 questions</v-card-title>
              <v-table density="compact">
                <thead><tr><th>When</th><th>Outcome</th><th>Model</th><th>Tools</th><th class="text-end">Calls</th><th class="text-end">Tokens in / out</th><th class="text-end">Time</th></tr></thead>
                <tbody>
                  <tr v-for="r in usage.data.value.recent" :key="r.id">
                    <td class="text-no-wrap">{{ ago(r.at) }}</td>
                    <td><v-chip :color="outcome(r.outcome).color" size="x-small" variant="tonal" label>{{ outcome(r.outcome).label }}</v-chip></td>
                    <td class="text-no-wrap">{{ r.model ?? '—' }}</td>
                    <td><code v-for="t in r.tools" :key="t" class="mr-1">{{ t }}</code><span v-if="!r.tools.length" class="muted">—</span></td>
                    <td class="text-end">{{ r.modelCalls }}</td>
                    <td class="text-end text-no-wrap">{{ num(r.inputTokens) }} / {{ num(r.outputTokens) }}</td>
                    <td class="text-end">{{ seconds(r.durationMs) }}</td>
                  </tr>
                </tbody>
              </v-table>
            </v-card>
          </template>
        </template>
      </v-window-item>
    </v-window>
  </div>
</template>

<style scoped>
.usage-tiles {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 12px;
}
@media (max-width: 960px) {
  .usage-tiles {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
.usage-value {
  font-family: var(--display);
  font-size: 1.9rem;
  font-weight: 600;
}
.usage-value small {
  font-size: 1.1rem;
  opacity: 0.7;
}
.tick {
  color: rgb(var(--v-theme-secondary));
  font-size: 1.1rem;
}
</style>
