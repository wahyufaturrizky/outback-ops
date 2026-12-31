<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import { mdiMagnify, mdiMapOutline, mdiTable } from '@mdi/js'
import { useWells } from '@/api/queries'
import { messageOf } from '@/api/client'
import { PageHeader, Sparkline, StatusChip } from '@/components/ui'
import WellMap from '@/components/WellMap.vue'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { history, latest } from '@/lib/telemetry'
import { label, num } from '@/lib/format'
import type { WellRow } from '@/api/types'

const router = useRouter()
const { data, isPending, error } = useWells()
const search = ref('')
const field = ref<string | null>(null)
const status = ref<string | null>(null)
const view = ref<'table' | 'map'>('table')

const fields = computed(() => [...new Set((data.value ?? []).map((w) => w.fieldName))].sort())
const rows = computed(() =>
  (data.value ?? []).filter((w) => (!field.value || w.fieldName === field.value) && (!status.value || w.status === status.value)),
)

const headers = [
  { title: 'Well', key: 'code' },
  { title: 'Field', key: 'fieldName' },
  { title: 'Type', key: 'type' },
  { title: 'Lift', key: 'lift' },
  { title: 'Status', key: 'status' },
  { title: 'Oil bbl/d', key: 'oilBbl', align: 'end' as const },
  { title: 'Gas GJ/d', key: 'gasGj', align: 'end' as const },
  { title: 'Water cut', key: 'waterCutPercent', align: 'end' as const },
  { title: 'Motor load, live', key: 'live', sortable: false },
]

const open = (_: unknown, { item }: { item: WellRow }) => router.push({ name: 'well', params: { id: item.id } })

const loadScene = () => import('@/scenes/wells')
const matches = (w: WellRow) => !search.value || `${w.code} ${w.name}`.toLowerCase().includes(search.value.trim().toLowerCase())
const scene = computed(() => {
  const shown = new Set(rows.value.filter(matches).map((w) => w.id))
  return (data.value ?? []).map((w) => {
    const reading = latest.get(w.id)
    const isRunning = reading ? reading.running : w.status !== 'ShutIn' && w.status !== 'Maintenance'
    return {
      id: w.id, field: w.fieldName, pumpjack: w.lift === 'RodPump', status: w.status, shown: shown.has(w.id),
      // Half strokes are close enough to look right, and keep the scene from being told about every tiny change.
      spm: isRunning ? Math.round((reading?.spm || w.strokesPerMin) * 2) / 2 : 0,
    }
  })
})
const signs = computed<Sign[]>(() => fields.value.map((f) => {
  const list = scene.value.filter((w) => w.field === f && w.shown)
  const alarms = list.filter((w) => w.status === 'Alarm').length
  return { id: f, text: `${f} · wells ${list.length}${alarms ? ` · ${alarms} in alarm` : ''}`, alert: alarms > 0 }
}))
</script>

<template>
  <div class="page">
    <PageHeader title="Wells" subtitle="Yesterday's measured rates, with live motor load from the field.">
      <v-btn-toggle v-model="view" mandatory density="comfortable" variant="outlined" divided>
        <v-btn value="table" :prepend-icon="mdiTable">Table</v-btn>
        <v-btn value="map" :prepend-icon="mdiMapOutline">Map</v-btn>
      </v-btn-toggle>
    </PageHeader>

    <v-alert v-if="error" type="error" variant="tonal">{{ messageOf(error) }}</v-alert>

    <ScenePanel v-if="data?.length" class="mb-4" title="Every well in 3D" :load="loadScene" :state="scene" :signs="signs" pickable :height="360"
                note="Green is producing, red is an alarm, yellow is maintenance and grey is shut in. Rod pumps nod at their live strokes per minute. The filters below apply here too. Click a well to open it, drag to turn."
                @pick="(id) => router.push({ name: 'well', params: { id } })" />

    <v-card>
      <div class="d-flex flex-wrap ga-3 pa-4">
        <v-text-field v-model="search" :prepend-inner-icon="mdiMagnify" label="Search wells" hide-details style="min-width: 240px" />
        <v-select v-model="field" :items="fields" label="Field" clearable hide-details style="max-width: 220px" />
        <v-select v-model="status" :items="[{ title: 'Producing', value: 'Producing' }, { title: 'Alarm', value: 'Alarm' }, { title: 'Maintenance', value: 'Maintenance' }, { title: 'Shut in', value: 'ShutIn' }]"
                  label="Status" clearable hide-details style="max-width: 200px" />
      </div>
      <v-data-table v-if="view === 'table'" :headers="headers" :items="rows" :search="search" :loading="isPending" items-per-page="50"
                    class="clickable" @click:row="open">
        <template #[`item.code`]="{ item }"><strong>{{ item.code }}</strong> <span class="muted">{{ item.name }}</span></template>
        <template #[`item.fieldName`]="{ item }"><div>{{ item.fieldName }}</div><div class="muted text-body-small">{{ item.basin }}</div></template>
        <template #[`item.type`]="{ item }">{{ label(item.type) }}</template>
        <template #[`item.lift`]="{ item }">{{ label(item.lift) }}</template>
        <template #[`item.status`]="{ item }"><StatusChip :value="item.status" /></template>
        <template #[`item.oilBbl`]="{ item }">{{ num(item.oilBbl) }}</template>
        <template #[`item.gasGj`]="{ item }">{{ num(item.gasGj) }}</template>
        <template #[`item.waterCutPercent`]="{ item }">{{ item.oilBbl > 0 ? `${num(item.waterCutPercent, 0)}%` : '–' }}</template>
        <template #[`item.live`]="{ item }">
          <div v-if="latest.get(item.id)?.running" class="d-flex align-center ga-2">
            <Sparkline :values="(history.get(item.id) ?? []).map((r) => r.motorLoadPct)" :width="90" :height="22"
                       :color="(latest.get(item.id)?.motorLoadPct ?? 0) > 95 ? 'rgb(var(--v-theme-error))' : 'rgb(var(--v-theme-secondary))'" />
            <span class="text-body-small">{{ num(latest.get(item.id)?.motorLoadPct, 0) }}%</span>
          </div>
          <span v-else class="muted text-body-small">Stopped</span>
        </template>
      </v-data-table>
      <div v-else class="px-4 pb-4"><WellMap :wells="rows" height="620px" /></div>
    </v-card>
  </div>
</template>
