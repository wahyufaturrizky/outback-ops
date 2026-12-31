<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useForm } from 'vee-validate'
import { z } from 'zod'
import { mdiPlus, mdiClose, mdiGasCylinder, mdiShieldCheck } from '@mdi/js'
import { keys, usePermit, usePermits, usePost, useWells, useWorkOrders } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { ActionInput, PermitDetail, PermitRow, PermitType } from '@/api/types'
import { useSession, P } from '@/stores/session'
import { PageHeader, StatusChip } from '@/components/ui'
import WorkflowPanel from '@/components/WorkflowPanel.vue'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { dateTime, label } from '@/lib/format'
import { zodSchema } from '@/lib/forms'

const route = useRoute()
const router = useRouter()
const session = useSession()
const list = usePermits()
const wells = useWells()
const workOrders = useWorkOrders()
const tab = ref<'live' | 'all'>('live')

const selected = computed(() => (typeof route.query.id === 'string' ? route.query.id : null))
const detail = usePermit(selected)
const select = (id: string | null) => router.replace({ query: id ? { id } : {} })

const rows = computed(() => (list.data.value ?? []).filter((p) => tab.value === 'all' || !['Closed', 'Rejected'].includes(p.status)))
const active = computed(() => (list.data.value ?? []).filter((p) => p.status === 'Active'))
const waiting = computed(() => (list.data.value ?? []).filter((p) => p.status === 'Requested' || p.status === 'HseChecked').length)

const headers = [
  { title: 'Ref', key: 'reference' },
  { title: 'Type', key: 'type' },
  { title: 'Well', key: 'wellCode' },
  { title: 'Work order', key: 'workOrderReference' },
  { title: 'Status', key: 'status' },
  { title: 'Requested by', key: 'requestedBy' },
  { title: 'Valid', key: 'validFrom' },
]

const act = usePost<ActionInput & { action: string }, PermitDetail>((b) => `/permits/${selected.value}/${b.action}`, [keys.permits])
const run = (action: string, input: ActionInput) => act.mutate({ action, ...input }, { onSuccess: () => detail.refetch() })

const loadScene = () => import('@/scenes/permits')
const scene = computed(() => (list.data.value ?? []).filter((p) => p.status !== 'Closed' && p.status !== 'Rejected').map(({ id, type, status }) => ({ id, type, status })))
const signs = computed<Sign[]>(() => {
  const count = (status: string) => scene.value.filter((p) => p.status === status).length
  return [
    { id: 'requested', text: `Requested · ${count('Requested')}` },
    { id: 'checked', text: `HSE checked · ${count('HseChecked')}` },
    { id: 'approved', text: `Approved · ${count('Approved')}` },
    { id: 'active', text: `Active on site · ${count('Active')}` },
  ]
})

// Request form
const requesting = ref(false)
const types: PermitType[] = ['HotWork', 'ColdWork', 'ConfinedSpace', 'ElectricalIsolation', 'WorkingAtHeight', 'Excavation']
const create = usePost<object, PermitDetail>(() => '/permits', [keys.permits])
const toLocal = (d: Date) => new Date(d.getTime() - d.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
const schema = z
  .object({
    wellId: z.string().min(1, 'Choose a well.'),
    workOrderId: z.string().nullable().optional(),
    type: z.enum(['HotWork', 'ColdWork', 'ConfinedSpace', 'ElectricalIsolation', 'WorkingAtHeight', 'Excavation']),
    description: z.string().trim().min(8, 'Describe the work.'),
    hazards: z.string().trim().min(4, 'List the hazards.'),
    controls: z.string().trim().min(4, 'List the controls for each hazard.'),
    gasTestRequired: z.boolean(),
    validFrom: z.string().min(1, 'Choose a start.'),
    validTo: z.string().min(1, 'Choose an end.'),
  })
  .refine((v) => new Date(v.validTo) > new Date(v.validFrom), { path: ['validTo'], message: 'End after the start.' })
  .refine((v) => +new Date(v.validTo) - +new Date(v.validFrom) <= 12 * 3600_000, { path: ['validTo'], message: 'One shift: 12 hours at most.' })
const form = useForm({ validationSchema: zodSchema(schema) })
const [wellId] = form.defineField('wellId')
const [workOrderId] = form.defineField('workOrderId')
const [type] = form.defineField('type')
const [description] = form.defineField('description')
const [hazards] = form.defineField('hazards')
const [controls] = form.defineField('controls')
const [gasTestRequired] = form.defineField('gasTestRequired')
const [validFrom] = form.defineField('validFrom')
const [validTo] = form.defineField('validTo')
const gasForced = computed(() => type.value === 'HotWork' || type.value === 'ConfinedSpace')
watch(gasForced, (forced) => forced && (gasTestRequired.value = true))

watch(requesting, (open) => {
  if (!open) return
  create.reset()
  const start = new Date(Date.now() + 30 * 60_000)
  form.resetForm({ values: { wellId: '', workOrderId: null, type: 'ColdWork', description: '', hazards: '', controls: '', gasTestRequired: false,
    validFrom: toLocal(start), validTo: toLocal(new Date(+start + 10 * 3600_000)) } })
})
const wellItems = computed(() => (wells.data.value ?? []).map((w) => ({ title: `${w.code} · ${w.fieldName}`, value: w.id })))
const woItems = computed(() => (workOrders.data.value ?? [])
  .filter((w) => w.wellId === wellId.value && ['Approved', 'InProgress'].includes(w.status))
  .map((w) => ({ title: `${w.reference} · ${w.title}`, value: w.id })))

const submit = form.handleSubmit(async (v) => {
  const result = await create.mutateAsync({ ...v, validFrom: new Date(v.validFrom).toISOString(), validTo: new Date(v.validTo).toISOString() })
  requesting.value = false
  select(result.permit.id)
})
</script>

<template>
  <div class="page">
    <PageHeader title="Permits to work" subtitle="No work on a live well without a permit: HSE checks it (with a gas test where needed), a supervisor approves it.">
      <v-btn v-if="session.can(P.requestPermit)" color="secondary" :prepend-icon="mdiPlus" @click="requesting = true">Request permit</v-btn>
    </PageHeader>

    <ScenePanel v-if="list.data.value" class="mb-4" title="At the gate" :load="loadScene" :state="scene" :signs="signs" pickable :height="320"
                note="One person is one open permit. The gate lets in active permits only, and each kind of work has its own place inside. Click a person to open the permit, drag to turn."
                @pick="select" />

    <v-row dense class="mb-2">
      <v-col cols="12" md="8">
        <v-card class="h-100 board">
          <div class="card-title">Live on site now</div>
          <v-card-text>
            <div v-if="active.length" class="d-flex flex-wrap ga-3">
              <button v-for="p in active" :key="p.id" class="tag" @click="select(p.id)">
                <v-icon :icon="mdiShieldCheck" color="success" />
                <span><strong>{{ p.reference }}</strong> {{ label(p.type) }}<br /><small class="muted">{{ p.wellCode }} · until {{ dateTime(p.validTo) }}</small></span>
              </button>
            </div>
            <p v-else class="muted">No permits are active right now.</p>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="4">
        <div class="kpi h-100" style="--accent: rgb(var(--v-theme-warning))">
          <div class="kpi-title">Waiting for HSE or approval</div>
          <div class="kpi-value">{{ waiting }}</div>
          <div class="kpi-foot muted">Gas tests must read below 10% LEL</div>
        </div>
      </v-col>
    </v-row>

    <v-alert v-if="list.error.value" type="error" variant="tonal">{{ messageOf(list.error.value) }}</v-alert>
    <v-card>
      <v-tabs v-model="tab" color="secondary" class="px-2">
        <v-tab value="live">Open</v-tab>
        <v-tab value="all">All</v-tab>
      </v-tabs>
      <v-data-table :headers="headers" :items="rows" :loading="list.isPending.value" class="clickable"
                    @click:row="(_: unknown, { item }: { item: PermitRow }) => select(item.id)">
        <template #[`item.reference`]="{ item }"><strong>{{ item.reference }}</strong></template>
        <template #[`item.type`]="{ item }">{{ label(item.type) }}</template>
        <template #[`item.workOrderReference`]="{ item }">{{ item.workOrderReference ?? '–' }}</template>
        <template #[`item.status`]="{ item }"><StatusChip :value="item.status" /></template>
        <template #[`item.validFrom`]="{ item }">{{ dateTime(item.validFrom) }} → {{ dateTime(item.validTo) }}</template>
      </v-data-table>
    </v-card>

    <v-navigation-drawer :model-value="!!selected" location="right" temporary disable-route-watcher width="540" @update:model-value="(v: boolean) => !v && select(null)">
      <div v-if="detail.data.value" class="pa-5">
        <div class="d-flex align-start justify-space-between ga-2">
          <div>
            <div class="muted text-body-medium">{{ detail.data.value.permit.reference }} · {{ detail.data.value.permit.wellCode }}</div>
            <h2 class="display text-headline-small mt-1">{{ label(detail.data.value.permit.type) }}</h2>
          </div>
          <v-btn icon variant="text" size="small" aria-label="Close" @click="select(null)"><v-icon :icon="mdiClose" /></v-btn>
        </div>
        <div class="d-flex flex-wrap ga-2 my-3">
          <StatusChip :value="detail.data.value.permit.status" />
          <v-chip v-if="detail.data.value.gasTestRequired" size="small" label :prepend-icon="mdiGasCylinder"
                  :color="detail.data.value.gasTestLelPercent == null ? 'warning' : 'success'" variant="tonal">
            {{ detail.data.value.gasTestLelPercent == null ? 'Gas test needed' : `Gas test ${detail.data.value.gasTestLelPercent}% LEL` }}
          </v-chip>
        </div>
        <div class="stack mb-4">
          <div><div class="block-label">Work</div>{{ detail.data.value.description }}</div>
          <div><div class="block-label">Hazards</div>{{ detail.data.value.hazards }}</div>
          <div><div class="block-label">Controls</div>{{ detail.data.value.controls }}</div>
        </div>
        <div class="facts mb-5">
          <div><span class="muted">Requested by</span>{{ detail.data.value.permit.requestedBy }}</div>
          <div><span class="muted">Work order</span>{{ detail.data.value.permit.workOrderReference ?? '–' }}</div>
          <div><span class="muted">From</span>{{ dateTime(detail.data.value.permit.validFrom) }}</div>
          <div><span class="muted">To</span>{{ dateTime(detail.data.value.permit.validTo) }}</div>
        </div>
        <WorkflowPanel :actions="detail.data.value.actions" :history="detail.data.value.history" :busy="act.isPending.value"
                       :error="act.error.value ? messageOf(act.error.value) : ''"
                       :extras="detail.data.value.gasTestRequired ? { 'hse-check': ['gasTest'] } : {}"
                       read-only-hint="Nothing for your role to do on this permit right now. Nobody may check or approve a permit they requested." @run="run" />
      </div>
      <v-skeleton-loader v-else type="article" class="pa-4" />
    </v-navigation-drawer>

    <v-dialog v-model="requesting" max-width="680">
      <v-card>
        <v-card-title class="pt-5 px-6">Request a permit to work</v-card-title>
        <form novalidate @submit.prevent="submit">
          <v-card-text class="px-6">
            <v-alert v-if="create.error.value" type="error" variant="tonal" density="compact" class="mb-4">{{ messageOf(create.error.value) }}</v-alert>
            <v-row dense>
              <v-col cols="12" sm="6"><v-autocomplete v-model="wellId" :items="wellItems" label="Well" :error-messages="form.errors.value.wellId" /></v-col>
              <v-col cols="12" sm="6"><v-select v-model="type" :items="types.map((t) => ({ title: label(t), value: t }))" label="Type of work" /></v-col>
              <v-col cols="12"><v-select v-model="workOrderId" :items="woItems" label="For work order (optional)" clearable :disabled="!woItems.length"
                                         :hint="wellId && !woItems.length ? 'No approved work orders on this well.' : ''" persistent-hint /></v-col>
              <v-col cols="12"><v-textarea v-model="description" label="Work to be done" :error-messages="form.errors.value.description" /></v-col>
              <v-col cols="12" sm="6"><v-textarea v-model="hazards" label="Hazards" :error-messages="form.errors.value.hazards" /></v-col>
              <v-col cols="12" sm="6"><v-textarea v-model="controls" label="Controls" :error-messages="form.errors.value.controls" /></v-col>
              <v-col cols="6"><v-text-field v-model="validFrom" type="datetime-local" label="From" :error-messages="form.errors.value.validFrom" /></v-col>
              <v-col cols="6"><v-text-field v-model="validTo" type="datetime-local" label="To" :error-messages="form.errors.value.validTo" /></v-col>
              <v-col cols="12"><v-checkbox v-model="gasTestRequired" :disabled="gasForced" label="Gas test before work starts"
                                           :hint="gasForced ? 'Always required for hot work and confined spaces.' : ''" persistent-hint /></v-col>
            </v-row>
          </v-card-text>
          <v-card-actions class="px-6 pb-5">
            <v-spacer />
            <v-btn variant="text" @click="requesting = false">Cancel</v-btn>
            <v-btn type="submit" color="secondary" variant="flat" :loading="create.isPending.value">Request</v-btn>
          </v-card-actions>
        </form>
      </v-card>
    </v-dialog>
  </div>
</template>

<style scoped>
.board {
  background: linear-gradient(160deg, rgba(var(--v-theme-success), 0.08), transparent 60%), rgb(var(--v-theme-surface));
}
.tag {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 10px 14px;
  border-radius: 10px;
  border: 1px solid rgba(var(--v-theme-success), 0.4);
  background: rgb(var(--v-theme-surface));
  color: inherit;
  text-align: left;
  cursor: pointer;
  line-height: 1.25;
}
.tag:hover {
  border-color: rgb(var(--v-theme-success));
}
</style>
