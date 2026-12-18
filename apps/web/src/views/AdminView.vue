<script setup lang="ts">
import { computed, ref } from 'vue'
import { mdiMicrosoft, mdiMagnify } from '@mdi/js'
import { useAudit, useRoles, useSetRole, useUsers } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { Role, UserRow } from '@/api/types'
import { useSession, P } from '@/stores/session'
import { PageHeader } from '@/components/ui'
import { ago, dateTime } from '@/lib/format'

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

/** A role-by-permission grid, so the access model can be read at a glance. */
const permissions = computed(() => [...new Set((roles.data.value ?? []).flatMap((r) => r.permissions))])
</script>

<template>
  <div class="page">
    <PageHeader title="Users & roles" subtitle="Who can do what. Every change is in the audit log." />

    <v-tabs v-model="tab" color="secondary" class="mb-4">
      <v-tab v-if="canManage" value="users">People</v-tab>
      <v-tab value="matrix">Access model</v-tab>
      <v-tab value="audit">Audit log</v-tab>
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
    </v-window>
  </div>
</template>

<style scoped>
.tick {
  color: rgb(var(--v-theme-secondary));
  font-size: 1.1rem;
}
</style>
