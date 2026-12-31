<script setup lang="ts">
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import VChart from 'vue-echarts'
import { mdiOil, mdiFire, mdiWater, mdiTimerSandComplete, mdiAlertOctagonOutline, mdiShieldCheckOutline, mdiChevronRight } from '@mdi/js'
import { useAcknowledgeAlarm, useDashboard } from '@/api/queries'
import { messageOf } from '@/api/client'
import { useSession, P } from '@/stores/session'
import { KpiTile, PageHeader, StatusChip, Sparkline } from '@/components/ui'
import WellMap from '@/components/WellMap.vue'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { tankLevel } from '@/scenes/state'
import { ago, date, fieldColours, num, shortDate } from '@/lib/format'
import { useChartBase } from '@/lib/charts'
import { history, latest } from '@/lib/telemetry'

const session = useSession()
const router = useRouter()
const { data, isPending, error } = useDashboard()
const ack = useAcknowledgeAlarm()
const base = useChartBase()

/** Live field totals from the telemetry feed, next to yesterday's measured totals. */
const liveOil = computed(() => [...latest.values()].reduce((s, r) => s + r.oilBpd, 0))
const liveGas = computed(() => [...latest.values()].reduce((s, r) => s + r.gasGjd, 0) / 1000)
const oilSpark = computed(() => {
  const series = [...history.values()]
  const n = Math.min(...series.map((s) => s.length), 60)
  if (!isFinite(n) || n < 2) return []
  return Array.from({ length: n }, (_, i) => series.reduce((s, list) => s + (list[list.length - n + i]?.oilBpd ?? 0), 0))
})

const trend = computed(() => {
  const d = data.value
  if (!d) return {}
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'axis', ...base.value.tooltip, valueFormatter: (v: number) => num(v) },
    legend: { top: 0, textStyle: base.value.text, icon: 'roundRect' },
    grid: { left: 8, right: 54, top: 36, bottom: 8, containLabel: true },
    xAxis: { type: 'category', data: d.dates.map(shortDate), boundaryGap: false, ...base.value.axis, splitLine: { show: false } },
    yAxis: [
      { type: 'value', name: 'Oil bbl/d', nameTextStyle: base.value.text, ...base.value.axis },
      { type: 'value', name: 'Gas TJ/d', nameTextStyle: base.value.text, ...base.value.axis, splitLine: { show: false } },
    ],
    series: [
      ...d.trend.filter((f) => f.oilBbl.some((v) => v > 0)).map((f) => ({
        name: `${f.fieldName} oil`, type: 'line', stack: 'oil', areaStyle: { opacity: 0.55 }, smooth: true, symbol: 'none',
        lineStyle: { width: 1 }, color: fieldColours[f.fieldCode], data: f.oilBbl,
      })),
      {
        name: 'Gas, all fields', type: 'line', yAxisIndex: 1, smooth: true, symbol: 'none', color: base.value.dark ? '#7cc4d6' : '#0e3b4f',
        lineStyle: { width: 2.5, type: 'dashed' },
        data: d.dates.map((_, i) => +d.trend.reduce((s, f) => s + (f.gasTj[i] ?? 0), 0).toFixed(2)),
      },
    ],
  }
})

const statusDonut = computed(() => {
  const d = data.value
  if (!d) return {}
  const colours: Record<string, string> = { Producing: '#2e7d5b', Alarm: '#e0412d', Maintenance: '#e0a100', ShutIn: '#8a949a' }
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'item', ...base.value.tooltip },
    series: [{
      type: 'pie', radius: ['58%', '82%'], padAngle: 2, itemStyle: { borderRadius: 4 }, label: { show: false },
      data: Object.entries(d.wellsByStatus).map(([name, value]) => ({ name: name === 'ShutIn' ? 'Shut in' : name, value, itemStyle: { color: colours[name] } })),
    }],
  }
})

const loadScene = () => import('@/scenes/operations')
const scene = computed(() => {
  const d = data.value!
  return {
    oil: tankLevel(d.oilBbl),
    producing: d.wellsByStatus.Producing ?? 0,
    wells: d.wells.length,
    alarms: d.openAlarms,
    workOrders: d.openWorkOrders,
    permits: d.activePermits,
  }
})
const signs = computed<Sign[]>(() => {
  const d = data.value!
  return [
    { id: '/wells', text: `${scene.value.producing} of ${d.wells.length} wells producing${d.openAlarms ? ` · alarms ${d.openAlarms}` : ''}`, alert: d.openAlarms > 0 },
    { id: 'oil', text: `Oil ${num(d.oilBbl.value)} bbl/d` },
    { id: '/work-orders', text: `Open work orders · ${d.openWorkOrders}` },
    { id: '/permits', text: `Active permits · ${d.activePermits}` },
    { id: '/hse', text: `${d.daysSinceLostTime} days without LTI` },
    { id: '/emissions', text: 'Emissions' },
  ]
})
</script>

<template>
  <div class="page">
    <PageHeader title="Operations" :subtitle="data ? `Measured production for ${date(data.asOf)}, with live telemetry from every well.` : ''" />

    <v-alert v-if="error" type="error" variant="tonal">{{ messageOf(error) }}</v-alert>
    <v-skeleton-loader v-if="isPending" type="card, card, card" />

    <template v-else-if="data">
      <div class="grid kpis mb-4">
        <KpiTile title="Oil" :value="data.oilBbl.value" :previous="data.oilBbl.previous" unit="bbl/d" :icon="mdiOil" accent="secondary" />
        <KpiTile title="Gas" :value="data.gasTj.value" :previous="data.gasTj.previous" unit="TJ/d" :digits="1" :icon="mdiFire" accent="info" />
        <KpiTile title="Water" :value="data.waterKl.value" :previous="data.waterKl.previous" unit="kL/d" good-when="down" :icon="mdiWater" accent="info" />
        <KpiTile title="Uptime" :value="data.uptimePercent.value" :previous="data.uptimePercent.previous" unit="%" :digits="1" :icon="mdiTimerSandComplete" accent="success" />
        <KpiTile title="Deferred oil" :value="data.deferredBbl" unit="bbl" good-when="none" note="Below each well's good day" :icon="mdiAlertOctagonOutline" accent="error" />
        <KpiTile title="Since last LTI" :value="data.daysSinceLostTime" unit="days" good-when="none" note="Lost-time injury" :icon="mdiShieldCheckOutline" accent="success" />
      </div>

      <ScenePanel class="mb-4" title="The operation in 3D" :load="loadScene" :state="scene" :signs="signs" pickable :height="340"
                  note="A diagram, not a real site. Tanks fill with yesterday's oil against the 7-day average, and a crate is an open work order (12 at most). Click a place to open its page, drag to turn."
                  @pick="router.push" />

      <v-row dense>
        <v-col cols="12" lg="8">
          <v-card class="h-100">
            <div class="card-title">Production, last 30 days</div>
            <v-chart class="chart" :option="trend" autoresize />
          </v-card>
        </v-col>
        <v-col cols="12" lg="4">
          <v-card class="h-100 live">
            <div class="card-title">Right now</div>
            <v-card-text>
              <div class="d-flex align-end ga-2">
                <span class="display text-display-medium">{{ num(liveOil) }}</span><span class="muted pb-1">bbl/d oil</span>
              </div>
              <Sparkline :values="oilSpark" color="rgb(var(--v-theme-secondary))" :width="300" :height="40" class="spark" />
              <div class="d-flex align-end ga-2 mt-2">
                <span class="display text-headline-large">{{ num(liveGas, 1) }}</span><span class="muted pb-1">TJ/d gas</span>
              </div>
              <v-divider class="my-4" />
              <div class="d-flex align-center ga-4">
                <v-chart class="donut" :option="statusDonut" autoresize />
                <div class="legend">
                  <div v-for="(n, s) in data.wellsByStatus" :key="s" class="d-flex justify-space-between ga-4">
                    <StatusChip :value="s" /> <strong>{{ n }}</strong>
                  </div>
                </div>
              </div>
              <div class="d-flex ga-2 mt-4">
                <v-chip variant="tonal" color="secondary" to="/work-orders">{{ data.openWorkOrders }} open work orders</v-chip>
                <v-chip variant="tonal" color="success" to="/permits">{{ data.activePermits }} active permits</v-chip>
              </div>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" lg="7">
          <v-card>
            <div class="card-title">Wells across the basins</div>
            <div class="pa-3"><WellMap :wells="data.wells" height="430px" /></div>
          </v-card>
        </v-col>
        <v-col cols="12" lg="5">
          <v-card class="h-100">
            <div class="card-title">Open alarms <v-chip size="x-small" color="error" variant="flat">{{ data.openAlarms }}</v-chip></div>
            <v-alert v-if="ack.error.value" type="error" variant="tonal" density="compact" class="mx-4 mt-3">{{ messageOf(ack.error.value) }}</v-alert>
            <v-list lines="two" class="py-2">
              <v-list-item v-for="a in data.alarms" :key="a.id" :to="`/wells/${a.wellId}`" class="alarm">
                <template #prepend><StatusChip :value="a.severity" class="mr-3" /></template>
                <v-list-item-title class="text-wrap">{{ a.message }}</v-list-item-title>
                <v-list-item-subtitle>{{ a.wellCode }} · {{ ago(a.raisedAt) }}</v-list-item-subtitle>
                <template #append>
                  <v-btn v-if="session.can(P.acknowledgeAlarms)" size="small" variant="tonal" :loading="ack.isPending.value && ack.variables.value === a.id"
                         @click.prevent.stop="ack.mutate(a.id)">Acknowledge</v-btn>
                  <v-icon v-else :icon="mdiChevronRight" />
                </template>
              </v-list-item>
              <v-list-item v-if="!data.alarms.length" title="No open alarms" subtitle="Every alarm has been acknowledged." />
            </v-list>
          </v-card>
        </v-col>
      </v-row>
    </template>
  </div>
</template>

<style scoped>
.chart {
  height: 360px;
  padding: 8px 12px 12px;
}
.donut {
  width: 130px;
  height: 130px;
  flex: none;
}
.legend {
  display: grid;
  gap: 6px;
  flex: 1;
}
.spark {
  margin-top: 4px;
  width: 100%;
}
.live {
  background: linear-gradient(160deg, rgba(var(--v-theme-secondary), 0.07), transparent 55%), rgb(var(--v-theme-surface));
}
.alarm :deep(.v-list-item-title) {
  font-weight: 500;
}
</style>
