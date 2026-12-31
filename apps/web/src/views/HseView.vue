<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import VChart from 'vue-echarts'
import { useForm } from 'vee-validate'
import { z } from 'zod'
import { mdiPlus, mdiClose, mdiShieldCheckOutline, mdiAlertOutline, mdiWaterAlertOutline, mdiKangaroo } from '@mdi/js'
import { keys, useFields, useHseSummary, useIncident, useIncidents, usePost, useWells } from '@/api/queries'
import { messageOf } from '@/api/client'
import type { ActionInput, IncidentDetail, IncidentRow, IncidentType } from '@/api/types'
import { useSession, P } from '@/stores/session'
import { KpiTile, PageHeader, StatusChip } from '@/components/ui'
import WorkflowPanel from '@/components/WorkflowPanel.vue'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { INCIDENTS } from '@/scenes/state'
import { dateTime, label, monthLabel } from '@/lib/format'
import { useChartBase } from '@/lib/charts'
import { zodSchema } from '@/lib/forms'

const route = useRoute()
const router = useRouter()
const session = useSession()
const summary = useHseSummary()
const list = useIncidents()
const fields = useFields()
const wells = useWells()
const base = useChartBase()

const selected = computed(() => (typeof route.query.id === 'string' ? route.query.id : null))
const detail = useIncident(selected)
const select = (id: string | null) => router.replace({ query: id ? { id } : {} })

const months = computed(() => {
  const s = summary.data.value
  if (!s) return {}
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'axis', ...base.value.tooltip },
    legend: { top: 0, textStyle: base.value.text, icon: 'roundRect' },
    grid: { left: 8, right: 8, top: 36, bottom: 8, containLabel: true },
    xAxis: { type: 'category', data: s.months.map((m) => monthLabel(m.month)), ...base.value.axis, splitLine: { show: false } },
    yAxis: { type: 'value', minInterval: 1, ...base.value.axis },
    series: [
      { name: 'Near misses', type: 'bar', stack: 'all', color: '#d99a2b', data: s.months.map((m) => m.nearMisses), itemStyle: { borderRadius: [0, 0, 0, 0] } },
      { name: 'Incidents', type: 'bar', stack: 'all', color: '#f26b1d', data: s.months.map((m) => m.incidents), itemStyle: { borderRadius: [4, 4, 0, 0] } },
      { name: 'Recordable', type: 'line', color: '#c0392b', symbolSize: 7, data: s.months.map((m) => m.recordables) },
    ],
  }
})

const byType = computed(() => {
  const s = summary.data.value
  if (!s) return {}
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'item', ...base.value.tooltip },
    color: ['#c0392b', '#d99a2b', '#2a6f97', '#7cc4d6', '#f26b1d', '#2e7d5b', '#8a949a'],
    legend: { bottom: 0, textStyle: base.value.text, icon: 'circle', itemWidth: 10, formatter: (n: string) => `${n}  ${Object.entries(s.byType).find(([k]) => label(k) === n)?.[1] ?? ''}` },
    series: [{
      type: 'pie', radius: ['48%', '78%'], center: ['50%', '40%'], padAngle: 2, itemStyle: { borderRadius: 4 },
      label: { show: false },
      data: Object.entries(s.byType).filter(([, v]) => v > 0).map(([k, v]) => ({ name: label(k), value: v })),
    }],
  }
})

const headers = [
  { title: 'Ref', key: 'reference' },
  { title: 'What happened', key: 'title' },
  { title: 'Type', key: 'type' },
  { title: 'Severity', key: 'severity' },
  { title: 'Where', key: 'fieldCode' },
  { title: 'When', key: 'occurredAt' },
  { title: 'Status', key: 'status' },
]

const act = usePost<ActionInput & { action: string }, IncidentDetail>((b) => `/hse/incidents/${selected.value}/${b.action}`, [keys.hse])
const run = (action: string, input: ActionInput) => act.mutate({ action, ...input }, { onSuccess: () => detail.refetch() })

const loadScene = () => import('@/scenes/hse')
const signs = computed<Sign[]>(() => INCIDENTS.map((t) => ({ id: t, text: `${label(t)} · ${summary.data.value?.byType[t] ?? 0}` })))

// Report form
const reporting = ref(false)
const types: IncidentType[] = ['NearMiss', 'Injury', 'Spill', 'GasRelease', 'VehicleWildlife', 'Environmental', 'PropertyDamage']
const create = usePost<object, IncidentDetail>(() => '/hse/incidents', [keys.hse])
const schema = z
  .object({
    fieldId: z.string().min(1, 'Choose the field.'),
    wellId: z.string().nullable().optional(),
    type: z.enum(['Injury', 'NearMiss', 'Spill', 'GasRelease', 'VehicleWildlife', 'Environmental', 'PropertyDamage']),
    severity: z.enum(['Low', 'Moderate', 'High', 'Critical']),
    title: z.string().trim().min(4, 'Give it a short title.').max(140),
    description: z.string().trim().min(10, 'Say what happened.'),
    occurredAt: z.string().min(1).refine((v) => new Date(v) <= new Date(), 'It cannot be in the future.'),
    lostTime: z.boolean(),
    recordable: z.boolean(),
    spillVolumeKl: z.coerce.number().positive('Enter the volume.').optional().or(z.literal('')),
  })
  .refine((v) => v.type !== 'Spill' || (typeof v.spillVolumeKl === 'number' && v.spillVolumeKl > 0), { path: ['spillVolumeKl'], message: 'Enter the spilled volume.' })
const form = useForm({ validationSchema: zodSchema(schema) })
const [fieldId] = form.defineField('fieldId')
const [wellId] = form.defineField('wellId')
const [type] = form.defineField('type')
const [severity] = form.defineField('severity')
const [title] = form.defineField('title')
const [description] = form.defineField('description')
const [occurredAt] = form.defineField('occurredAt')
const [lostTime] = form.defineField('lostTime')
const [recordable] = form.defineField('recordable')
const [spillVolumeKl] = form.defineField('spillVolumeKl')

watch(reporting, (open) => {
  if (!open) return
  create.reset()
  const now = new Date()
  form.resetForm({ values: { fieldId: '', wellId: null, type: 'NearMiss', severity: 'Low', title: '', description: '',
    occurredAt: new Date(now.getTime() - now.getTimezoneOffset() * 60_000).toISOString().slice(0, 16), lostTime: false, recordable: false, spillVolumeKl: '' } })
})
watch(fieldId, () => (wellId.value = null))
const fieldWells = computed(() => {
  const code = fields.data.value?.find((f) => f.id === fieldId.value)?.code
  return (wells.data.value ?? []).filter((w) => w.fieldCode === code).map((w) => ({ title: w.code, value: w.id }))
})

const submit = form.handleSubmit(async (v) => {
  const result = await create.mutateAsync({ ...v, occurredAt: new Date(v.occurredAt).toISOString(), spillVolumeKl: v.spillVolumeKl === '' ? null : v.spillVolumeKl })
  reporting.value = false
  select(result.incident.id)
})
</script>

<template>
  <div class="page">
    <PageHeader title="Health, safety & environment" subtitle="Incidents and near misses across every field, rates per million hours worked.">
      <v-btn v-if="session.can(P.reportIncident)" color="secondary" :prepend-icon="mdiPlus" @click="reporting = true">Report incident</v-btn>
    </PageHeader>

    <v-alert v-if="summary.error.value" type="error" variant="tonal">{{ messageOf(summary.error.value) }}</v-alert>
    <div v-if="summary.data.value" class="grid kpis mb-4">
      <KpiTile title="Days since LTI" :value="summary.data.value.daysSinceLostTime" good-when="none" note="Lost-time injury" :icon="mdiShieldCheckOutline" accent="success" />
      <KpiTile title="TRIFR, 12 months" :value="summary.data.value.trifr" :digits="2" good-when="none" note="Recordables per million hours" accent="warning" />
      <KpiTile title="LTIFR, 12 months" :value="summary.data.value.ltifr" :digits="2" good-when="none" note="Lost time per million hours" accent="error" />
      <KpiTile title="Open incidents" :value="summary.data.value.openIncidents" good-when="none" note="Reported or under investigation" :icon="mdiAlertOutline" accent="secondary" />
      <KpiTile title="Near misses" :value="summary.data.value.nearMisses12m" good-when="none" note="Reported in 12 months: more is healthy" :icon="mdiKangaroo" accent="accent" />
      <KpiTile title="Spilled" :value="summary.data.value.spilledKl12m" :digits="1" unit="kL" good-when="none" note="12 months" :icon="mdiWaterAlertOutline" accent="info" />
    </div>

    <ScenePanel v-if="summary.data.value" class="mb-4" title="What happens in the field" :load="loadScene" :state="summary.data.value.byType" :signs="signs" :height="320"
                note="The higher the plinth, the more reports of that type. Many near misses are a good sign: people report them. Drag to turn." />

    <v-row dense class="mb-2">
      <v-col cols="12" lg="8">
        <v-card class="h-100">
          <div class="card-title">Last 12 months</div>
          <v-chart :option="months" autoresize style="height: 280px" class="pa-3" />
        </v-card>
      </v-col>
      <v-col cols="12" lg="4">
        <v-card class="h-100">
          <div class="card-title">By type</div>
          <v-chart :option="byType" autoresize style="height: 280px" />
        </v-card>
      </v-col>
    </v-row>

    <v-card>
      <div class="card-title">Register</div>
      <v-data-table :headers="headers" :items="list.data.value ?? []" :loading="list.isPending.value" class="clickable mt-2"
                    @click:row="(_: unknown, { item }: { item: IncidentRow }) => select(item.id)">
        <template #[`item.reference`]="{ item }"><strong>{{ item.reference }}</strong></template>
        <template #[`item.type`]="{ item }">{{ label(item.type) }}</template>
        <template #[`item.severity`]="{ item }"><StatusChip :value="item.severity" /></template>
        <template #[`item.fieldCode`]="{ item }">{{ item.fieldCode }}{{ item.wellCode ? ` · ${item.wellCode}` : '' }}</template>
        <template #[`item.occurredAt`]="{ item }">{{ dateTime(item.occurredAt) }}</template>
        <template #[`item.status`]="{ item }"><StatusChip :value="item.status" /></template>
      </v-data-table>
    </v-card>

    <v-navigation-drawer :model-value="!!selected" location="right" temporary disable-route-watcher width="540" @update:model-value="(v: boolean) => !v && select(null)">
      <div v-if="detail.data.value" class="pa-5">
        <div class="d-flex align-start justify-space-between ga-2">
          <div>
            <div class="muted text-body-medium">{{ detail.data.value.incident.reference }} · {{ label(detail.data.value.incident.type) }}</div>
            <h2 class="display text-headline-small mt-1">{{ detail.data.value.incident.title }}</h2>
          </div>
          <v-btn icon variant="text" size="small" aria-label="Close" @click="select(null)"><v-icon :icon="mdiClose" /></v-btn>
        </div>
        <div class="d-flex flex-wrap ga-2 my-3">
          <StatusChip :value="detail.data.value.incident.status" />
          <StatusChip :value="detail.data.value.incident.severity" />
          <v-chip v-if="detail.data.value.incident.lostTime" size="small" color="error" label>Lost time</v-chip>
          <v-chip v-else-if="detail.data.value.incident.recordable" size="small" color="warning" label>Recordable</v-chip>
        </div>
        <p class="mb-4">{{ detail.data.value.description }}</p>
        <div class="facts mb-4">
          <div><span class="muted">Where</span>{{ detail.data.value.incident.fieldCode }}{{ detail.data.value.incident.wellCode ? ` · ${detail.data.value.incident.wellCode}` : '' }}</div>
          <div><span class="muted">When</span>{{ dateTime(detail.data.value.incident.occurredAt) }}</div>
          <div><span class="muted">Reported by</span>{{ detail.data.value.incident.reportedBy }}</div>
          <div><span class="muted">Investigator</span>{{ detail.data.value.incident.investigator ?? '–' }}</div>
          <div v-if="detail.data.value.spillVolumeKl"><span class="muted">Spilled</span>{{ detail.data.value.spillVolumeKl }} kL</div>
        </div>
        <div v-if="detail.data.value.rootCause" class="stack mb-4">
          <div><div class="block-label">Root cause</div>{{ detail.data.value.rootCause }}</div>
          <div><div class="block-label">Actions</div>{{ detail.data.value.actions }}</div>
        </div>
        <WorkflowPanel :actions="detail.data.value.actionsAllowed" :history="detail.data.value.history" :busy="act.isPending.value"
                       :error="act.error.value ? messageOf(act.error.value) : ''" :extras="{ close: ['rootCause'] }"
                       read-only-hint="Only an HSE officer investigates and closes incidents." @run="run" />
      </div>
      <v-skeleton-loader v-else type="article" class="pa-4" />
    </v-navigation-drawer>

    <v-dialog v-model="reporting" max-width="680">
      <v-card>
        <v-card-title class="pt-5 px-6">Report an incident or near miss</v-card-title>
        <form novalidate @submit.prevent="submit">
          <v-card-text class="px-6">
            <v-alert v-if="create.error.value" type="error" variant="tonal" density="compact" class="mb-4">{{ messageOf(create.error.value) }}</v-alert>
            <v-row dense>
              <v-col cols="12" sm="6"><v-select v-model="type" :items="types.map((t) => ({ title: label(t), value: t }))" label="Type" /></v-col>
              <v-col cols="12" sm="6"><v-select v-model="severity" :items="['Low', 'Moderate', 'High', 'Critical']" label="Severity" /></v-col>
              <v-col cols="12" sm="6"><v-select v-model="fieldId" :items="(fields.data.value ?? []).map((f) => ({ title: `${f.name}, ${f.basin}`, value: f.id }))" label="Field" :error-messages="form.errors.value.fieldId" /></v-col>
              <v-col cols="12" sm="6"><v-select v-model="wellId" :items="fieldWells" label="Well (optional)" clearable :disabled="!fieldId" /></v-col>
              <v-col cols="12"><v-text-field v-model="title" label="Title" :error-messages="form.errors.value.title" /></v-col>
              <v-col cols="12"><v-textarea v-model="description" label="What happened" :error-messages="form.errors.value.description" /></v-col>
              <v-col cols="12" sm="6"><v-text-field v-model="occurredAt" type="datetime-local" label="When" :error-messages="form.errors.value.occurredAt" /></v-col>
              <v-col v-if="type === 'Spill'" cols="12" sm="6"><v-text-field v-model="spillVolumeKl" type="number" label="Volume" suffix="kL" :error-messages="form.errors.value.spillVolumeKl" /></v-col>
              <v-col cols="12" class="d-flex flex-wrap ga-4">
                <v-checkbox v-model="recordable" label="Needed more than first aid" />
                <v-checkbox v-model="lostTime" label="Someone missed their next shift" />
              </v-col>
            </v-row>
          </v-card-text>
          <v-card-actions class="px-6 pb-5">
            <v-spacer />
            <v-btn variant="text" @click="reporting = false">Cancel</v-btn>
            <v-btn type="submit" color="secondary" variant="flat" :loading="create.isPending.value">Report</v-btn>
          </v-card-actions>
        </form>
      </v-card>
    </v-dialog>
  </div>
</template>
