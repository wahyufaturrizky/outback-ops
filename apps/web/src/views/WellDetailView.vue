<script setup lang="ts">
import { computed, defineAsyncComponent, onBeforeUnmount, ref, watchEffect } from 'vue'
import { assistantContext } from '@/lib/assistant'
import { useRouter } from 'vue-router'
import { useTheme } from 'vuetify'
import VChart from 'vue-echarts'
import { mdiArrowLeft, mdiWrenchOutline, mdiStethoscope } from '@mdi/js'
import { useDynaCard, useWell } from '@/api/queries'
import { messageOf } from '@/api/client'
import { useSession, P } from '@/stores/session'
import { PageHeader, Sparkline, StatusChip } from '@/components/ui'
import DynaCardChart from '@/components/DynaCardChart.vue'
import WorkOrderForm from '@/components/WorkOrderForm.vue'
import ScenePanel from '@/components/ScenePanel.vue'
import { history, latest } from '@/lib/telemetry'
import { ago, date, label, num, shortDate } from '@/lib/format'
import { useChartBase } from '@/lib/charts'

// Three.js is large, so the 3D pumpjack loads only when this page opens.
const Pumpjack3D = defineAsyncComponent(() => import('@/components/Pumpjack3D.vue'))

const props = defineProps<{ id: string }>()
const router = useRouter()
const theme = useTheme()
const session = useSession()
const base = useChartBase()
const { data, isPending, error } = useWell(() => props.id)
// The assistant offers to sum up the well on screen.
watchEffect(() => (assistantContext.value = data.value?.well.code ?? null))
onBeforeUnmount(() => (assistantContext.value = null))
const isRodPump = computed(() => data.value?.well.lift === 'RodPump')
const card = useDynaCard(() => props.id, isRodPump)
const raise = ref(false)

const reading = computed(() => latest.get(props.id))
const readings = computed(() => history.get(props.id) ?? [])
const gauges = computed(() => {
  const r = reading.value
  return [
    { label: 'Strokes / min', value: r?.spm, digits: 1, key: 'spm' as const, warn: false },
    { label: 'Motor load', value: r?.motorLoadPct, digits: 0, unit: '%', key: 'motorLoadPct' as const, warn: (r?.motorLoadPct ?? 0) > 95 },
    { label: 'Tubing', value: r?.tubingKpa, digits: 0, unit: 'kPa', key: 'tubingKpa' as const, warn: false },
    { label: 'Casing', value: r?.casingKpa, digits: 0, unit: 'kPa', key: 'casingKpa' as const, warn: (r?.casingKpa ?? 0) > 1050 },
    { label: 'Flowline', value: r?.flowTempC, digits: 1, unit: '°C', key: 'flowTempC' as const, warn: (r?.flowTempC ?? 0) > 55 },
    { label: 'Oil now', value: r?.oilBpd, digits: 0, unit: 'bbl/d', key: 'oilBpd' as const, warn: false },
  ]
})

const production = computed(() => {
  const p = data.value?.production ?? []
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'axis', ...base.value.tooltip },
    legend: { top: 0, textStyle: base.value.text, icon: 'roundRect' },
    grid: { left: 8, right: 8, top: 36, bottom: 8, containLabel: true },
    xAxis: { type: 'category', data: p.map((x) => shortDate(x.date)), ...base.value.axis, splitLine: { show: false } },
    yAxis: { type: 'value', ...base.value.axis },
    series: [
      { name: 'Oil bbl', type: 'line', smooth: true, showSymbol: false, color: '#f26b1d', areaStyle: { opacity: 0.12 }, data: p.map((x) => x.oilBbl) },
      { name: 'Gas GJ', type: 'line', smooth: true, showSymbol: false, color: base.value.dark ? '#7cc4d6' : '#2a6f97', data: p.map((x) => x.gasGj) },
      { name: 'Water kL', type: 'line', smooth: true, showSymbol: false, color: '#8a949a', lineStyle: { type: 'dashed' }, data: p.map((x) => x.waterKl) },
    ],
  }
})

const loadScene = () => import('@/scenes/wellsite')
const lifts: Record<string, string> = {
  Esp: 'An electric pump at the bottom pushes the fluid up. Power comes down the cable.',
  GasLift: 'Compressed gas goes in through the gold valves. The bubbles grow as they rise and lift the fluid.',
  Flowing: 'The pressure underground is enough: nothing pumps.',
}
const wellsite = computed(() => {
  const w = data.value!.well
  return { lift: w.lift, type: w.type, running: reading.value?.running ?? w.status !== 'ShutIn' }
})

function raised(id: string) {
  raise.value = false
  router.push({ name: 'work-orders', query: { id } })
}
</script>

<template>
  <div class="page">
    <v-btn variant="text" :prepend-icon="mdiArrowLeft" class="mb-2 ml-n3" to="/wells">All wells</v-btn>
    <v-alert v-if="error" type="error" variant="tonal">{{ messageOf(error) }}</v-alert>
    <v-skeleton-loader v-if="isPending" type="heading, card, card" />

    <template v-else-if="data">
      <PageHeader :title="`${data.well.code} · ${data.well.name}`"
                  :subtitle="`${data.well.fieldName}, ${data.well.basin} · ${label(data.well.type)} · ${label(data.well.lift)} · ${num(data.well.depthM)} m · spudded ${date(data.spudDate)}`">
        <StatusChip :value="data.well.status" size="default" />
        <v-btn v-if="session.can(P.raiseWorkOrder)" color="secondary" :prepend-icon="mdiWrenchOutline" @click="raise = true">Raise work order</v-btn>
      </PageHeader>

      <div class="grid gauges mb-4">
        <div v-for="g in gauges" :key="g.label" class="gauge" :class="{ warn: g.warn }">
          <div class="kpi-title">{{ g.label }}</div>
          <div class="kpi-value">{{ reading?.running || g.key.endsWith('Kpa') || g.key === 'flowTempC' ? num(g.value, g.digits) : '–' }}<small v-if="g.unit">{{ g.unit }}</small></div>
          <Sparkline :values="readings.map((r) => r[g.key])" :width="160" :height="26" :color="g.warn ? 'rgb(var(--v-theme-error))' : 'rgb(var(--v-theme-secondary))'" class="w-100" />
        </div>
      </div>

      <v-row dense>
        <v-col v-if="isRodPump" cols="12" lg="7">
          <v-card class="h-100">
            <div class="card-title">Dynamometer card</div>
            <v-card-text>
              <DynaCardChart v-if="card.data.value" :card="card.data.value" />
              <v-skeleton-loader v-else type="image" />
            </v-card-text>
          </v-card>
        </v-col>
        <v-col v-if="isRodPump && data.diagnosis" cols="12" lg="5">
          <v-card class="h-100 diagnosis" :class="data.diagnosis.condition === 'Normal' ? 'ok' : 'issue'">
            <div class="card-title"><v-icon :icon="mdiStethoscope" size="20" /> Pump diagnosis</div>
            <v-card-text>
              <div class="d-flex align-center ga-3 mb-3">
                <span class="display text-headline-large">{{ data.diagnosis.label }}</span>
                <StatusChip :value="data.diagnosis.suggestedPriority" />
              </div>
              <div class="d-flex ga-6 mb-4">
                <div><div class="kpi-title">Pump fillage</div><div class="display text-headline-large">{{ data.diagnosis.fillagePercent }}%</div></div>
                <div><div class="kpi-title">Confidence</div><div class="display text-headline-large">{{ Math.round(data.diagnosis.confidence * 100) }}%</div></div>
              </div>
              <p class="mb-3">{{ data.diagnosis.explanation }}</p>
              <p class="font-weight-medium"><span class="muted">Recommended:</span> {{ data.diagnosis.recommendation }}</p>
              <v-btn v-if="session.can(P.raiseWorkOrder) && data.diagnosis.condition !== 'Normal'" class="mt-4" color="secondary" variant="tonal" @click="raise = true">
                Raise a predictive work order
              </v-btn>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" lg="7">
          <v-card>
            <div class="card-title">Production, last 60 days</div>
            <v-chart :option="production" autoresize style="height: 300px" class="pa-3" />
          </v-card>
        </v-col>
        <v-col cols="12" lg="5">
          <v-card class="h-100">
            <div class="card-title">{{ isRodPump ? 'Pumping unit, live' : 'Wellsite' }}</div>
            <v-card-text>
              <Pumpjack3D v-if="isRodPump" :spm="reading?.spm || data.well.strokesPerMin" :running="reading?.running ?? data.well.status !== 'ShutIn'"
                          :dark="theme.current.value.dark" />
              <ScenePanel v-else :key="data.well.id" bare title="Wellsite" :load="loadScene" :state="wellsite" :height="320"
                          :signs="[{ id: 'lift', text: `${label(data.well.lift)} · ${num(data.well.depthM)} m deep` }]"
                          :note="`${lifts[data.well.lift] ?? ''} A diagram, not to scale.`" />
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" md="4">
          <v-card class="h-100">
            <div class="card-title">Alarms</div>
            <v-list density="compact">
              <v-list-item v-for="a in data.alarms" :key="a.id" :title="a.message" :subtitle="`${ago(a.raisedAt)}${a.acknowledgedBy ? ` · acknowledged by ${a.acknowledgedBy}` : ''}`">
                <template #prepend><StatusChip :value="a.severity" class="mr-2" /></template>
              </v-list-item>
              <v-list-item v-if="!data.alarms.length" title="No alarms on this well" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card class="h-100">
            <div class="card-title">Work orders</div>
            <v-list density="compact">
              <v-list-item v-for="w in data.workOrders" :key="w.id" :to="{ name: 'work-orders', query: { id: w.id } }" :title="w.title" :subtitle="w.reference">
                <template #append><StatusChip :value="w.status" /></template>
              </v-list-item>
              <v-list-item v-if="!data.workOrders.length" title="No work orders yet" />
            </v-list>
          </v-card>
        </v-col>
        <v-col cols="12" md="4">
          <v-card class="h-100">
            <div class="card-title">Permits to work</div>
            <v-list density="compact">
              <v-list-item v-for="p in data.permits" :key="p.id" :to="{ name: 'permits', query: { id: p.id } }" :title="p.title" :subtitle="p.reference">
                <template #append><StatusChip :value="p.status" /></template>
              </v-list-item>
              <v-list-item v-if="!data.permits.length" title="No permits yet" />
            </v-list>
          </v-card>
        </v-col>
      </v-row>

      <WorkOrderForm v-model="raise" :well-id="data.well.id"
                     :preset="data.diagnosis && data.diagnosis.condition !== 'Normal'
                       ? { title: `Fix ${data.diagnosis.label.toLowerCase()} on ${data.well.code}`, description: `${data.diagnosis.explanation} ${data.diagnosis.recommendation}`, priority: data.diagnosis.suggestedPriority, type: 'Predictive' }
                       : undefined"
                     @created="raised" />
    </template>
  </div>
</template>

<style scoped>
.gauges {
  grid-template-columns: repeat(auto-fill, minmax(170px, 1fr));
}
.gauge {
  padding: 14px 16px 10px;
  border-radius: 12px;
  background: rgb(var(--v-theme-surface));
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
}
.gauge .kpi-value {
  font-size: 1.9rem;
}
.gauge.warn {
  border-color: rgb(var(--v-theme-error));
  background: rgba(var(--v-theme-error), 0.06);
}
.diagnosis.issue {
  background: linear-gradient(160deg, rgba(var(--v-theme-secondary), 0.1), transparent 60%), rgb(var(--v-theme-surface));
}
.diagnosis.ok {
  background: linear-gradient(160deg, rgba(var(--v-theme-success), 0.1), transparent 60%), rgb(var(--v-theme-surface));
}
</style>
