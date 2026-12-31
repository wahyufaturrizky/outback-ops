<script setup lang="ts">
import { computed } from 'vue'
import VChart from 'vue-echarts'
import { mdiFactory, mdiMoleculeCo2, mdiChartLine, mdiMagnifyScan } from '@mdi/js'
import { useEmissions } from '@/api/queries'
import { messageOf } from '@/api/client'
import { KpiTile, PageHeader } from '@/components/ui'
import { compact, fieldColours, monthLabel, num } from '@/lib/format'
import { useChartBase } from '@/lib/charts'
import ScenePanel, { type Sign } from '@/components/ScenePanel.vue'
import { facilityLevels } from '@/scenes/state'

const { data, isPending, error } = useEmissions()
const base = useChartBase()

const bySource = computed(() => {
  const d = data.value
  if (!d) return {}
  const series = [
    { key: 'combustionT', name: 'Combustion', colour: '#2a6f97' },
    { key: 'flaringT', name: 'Flaring', colour: '#f26b1d' },
    { key: 'ventingT', name: 'Venting (methane)', colour: '#d99a2b' },
    { key: 'fugitiveT', name: 'Fugitive (methane)', colour: '#b4572a' },
  ] as const
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'axis', ...base.value.tooltip, valueFormatter: (v: number) => `${num(v)} t` },
    legend: { top: 0, textStyle: base.value.text, icon: 'roundRect' },
    grid: { left: 8, right: 56, top: 40, bottom: 8, containLabel: true },
    xAxis: { type: 'category', data: d.months.map((m) => monthLabel(m.month)), ...base.value.axis, splitLine: { show: false } },
    yAxis: [
      { type: 'value', name: 't CO₂-e', nameTextStyle: base.value.text, ...base.value.axis, axisLabel: { ...base.value.axis.axisLabel, formatter: compact } },
      { type: 'value', name: 'kg / GJ', nameTextStyle: base.value.text, ...base.value.axis, splitLine: { show: false } },
    ],
    series: [
      ...series.map((s) => ({ name: s.name, type: 'bar', stack: 'total', color: s.colour, barMaxWidth: 26, data: d.months.map((m) => m[s.key]) })),
      { name: 'Intensity', type: 'line', yAxisIndex: 1, smooth: true, symbolSize: 6, color: base.value.dark ? '#e8edf0' : '#0e3b4f', lineStyle: { width: 2.5 },
        data: d.months.map((m) => m.intensityKgPerGj), tooltip: { valueFormatter: (v: number) => `${v} kg CO₂-e/GJ` } },
    ],
  }
})

const facilities = computed(() => {
  const d = data.value
  if (!d) return {}
  const covered = d.facilities.filter((f) => f.covered)
  return {
    textStyle: base.value.text,
    tooltip: { trigger: 'axis', ...base.value.tooltip, valueFormatter: (v: number) => `${num(v)} t` },
    legend: { top: 0, textStyle: base.value.text, icon: 'roundRect' },
    grid: { left: 8, right: 16, top: 40, bottom: 8, containLabel: true },
    xAxis: { type: 'category', data: covered.map((f) => f.name), ...base.value.axis, splitLine: { show: false } },
    yAxis: { type: 'value', ...base.value.axis, axisLabel: { ...base.value.axis.axisLabel, formatter: compact } },
    series: [
      { name: 'Last 12 months', type: 'bar', barMaxWidth: 48, color: '#8a9ba8', data: covered.map((f) => ({ value: f.last12MonthsT, itemStyle: { color: fieldColours[f.code], borderRadius: [6, 6, 0, 0] } })) },
      { name: 'Safeguard baseline', type: 'line', symbol: 'rect', symbolSize: [56, 3], lineStyle: { opacity: 0 }, color: base.value.dark ? '#e8edf0' : '#0e3b4f',
        data: covered.map((f) => f.baselineT) },
    ],
  }
})

const loadScene = () => import('@/scenes/emissions')
const scene = computed(() => facilityLevels(data.value!.facilities))
const signs = computed<Sign[]>(() => data.value!.facilities.flatMap((f) => [
  { id: f.code, text: `${f.name} · ${compact(f.last12MonthsT)} t`, alert: f.covered && f.headroomT < 0 },
  ...(f.covered ? [{ id: `${f.code}-base`, text: `Baseline ${compact(f.baselineT)} t` }] : []),
]))
</script>

<template>
  <div class="page">
    <PageHeader title="Emissions" subtitle="Scope 1 emissions by source, intensity per unit of energy produced, and each facility against its Safeguard Mechanism baseline." />

    <v-alert v-if="error" type="error" variant="tonal">{{ messageOf(error) }}</v-alert>
    <v-skeleton-loader v-if="isPending" type="card, card" />

    <template v-else-if="data">
      <div class="grid kpis mb-4">
        <KpiTile title="Scope 1, 12 months" :value="data.last12MonthsT" :previous="data.previous12MonthsT" unit="t CO₂-e" good-when="down"
                 note="vs the 12 months before" :icon="mdiMoleculeCo2" accent="secondary" />
        <KpiTile title="Intensity" :value="data.intensityKgPerGj" :previous="data.previousIntensityKgPerGj" :digits="2" unit="kg/GJ" good-when="down"
                 note="vs the 12 months before" :icon="mdiChartLine" accent="info" />
        <KpiTile title="Methane share" :value="data.methaneSharePercent" :digits="1" unit="%" good-when="none" note="Venting and fugitive" accent="accent" />
        <KpiTile title="Leaks to repair" :value="data.openLeaks" good-when="none" note="Found by LDAR surveys, not yet fixed" :icon="mdiMagnifyScan" accent="error" />
      </div>

      <ScenePanel class="mb-4" title="Facilities against their baseline" :load="loadScene" :state="scene" :signs="signs" :height="340"
                  note="Each tube is a facility's Scope 1 emissions of the last 12 months, all at one scale. The gold ring is its Safeguard baseline. A warning post is a leak to repair, 3 at most. Drag to turn." />

      <v-row dense>
        <v-col cols="12" lg="8">
          <v-card class="h-100">
            <div class="card-title">Monthly emissions by source</div>
            <v-chart :option="bySource" autoresize style="height: 360px" class="pa-3" />
          </v-card>
        </v-col>
        <v-col cols="12" lg="4">
          <v-card class="h-100">
            <div class="card-title"><v-icon :icon="mdiFactory" size="20" />Safeguard facilities</div>
            <v-chart :option="facilities" autoresize style="height: 260px" class="pa-3" />
            <v-card-text class="pt-0 text-body-medium muted">
              Facilities over {{ compact(data.thresholdT) }} t CO₂-e a year have a baseline that falls {{ data.baselineDeclinePercent }}% a year to 2030.
              Emissions above it must be offset with ACCUs or SMCs.
            </v-card-text>
          </v-card>
        </v-col>
        <v-col cols="12">
          <v-card>
            <div class="card-title">By facility, last 12 months</div>
            <v-table class="mt-2">
              <thead>
                <tr><th>Facility</th><th class="text-end">Emissions t</th><th class="text-end">Baseline t</th><th>Headroom</th><th class="text-end">kg/GJ</th><th class="text-end">Methane</th><th class="text-end">Leaks fixed</th></tr>
              </thead>
              <tbody>
                <tr v-for="f in data.facilities" :key="f.code">
                  <td><span class="dot" :style="{ background: fieldColours[f.code] }" /> <strong>{{ f.name }}</strong> <span class="muted">· {{ f.state }}</span></td>
                  <td class="text-end">{{ num(f.last12MonthsT) }}</td>
                  <td class="text-end">{{ f.covered ? num(f.baselineT) : '–' }}</td>
                  <td style="min-width: 220px">
                    <template v-if="f.covered">
                      <v-progress-linear :model-value="(f.last12MonthsT / f.baselineT) * 100" :color="f.headroomT < 0 ? 'error' : f.headroomT < f.baselineT * 0.08 ? 'warning' : 'success'"
                                         height="8" rounded />
                      <small :class="f.headroomT < 0 ? 'text-error' : 'muted'">
                        {{ f.headroomT < 0 ? `${num(-f.headroomT)} t over: offsets needed` : `${num(f.headroomT)} t under baseline` }}
                      </small>
                    </template>
                    <small v-else class="muted">Below the Safeguard threshold</small>
                  </td>
                  <td class="text-end">{{ num(f.intensityKgPerGj, 2) }}</td>
                  <td class="text-end">{{ num(f.methaneSharePercent, 1) }}%</td>
                  <td class="text-end">{{ f.leaksRepaired }} / {{ f.leaksFound }}</td>
                </tr>
              </tbody>
            </v-table>
          </v-card>
        </v-col>
      </v-row>
      <p class="text-body-small muted mt-4">Illustrative data. Real reporting follows the NGER Act methods for each source.</p>
    </template>
  </div>
</template>

<style scoped>
.dot {
  display: inline-block;
  width: 10px;
  height: 10px;
  border-radius: 3px;
  margin-right: 4px;
}
</style>
