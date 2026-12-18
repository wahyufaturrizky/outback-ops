<script setup lang="ts">
/** The dynamometer card: load against rod position through one stroke, at the surface and at the pump. */
import { computed } from 'vue'
import VChart from 'vue-echarts'
import type { DynaCard } from '@/api/types'
import { useChartBase } from '@/lib/charts'

const props = defineProps<{ card: DynaCard }>()
const base = useChartBase()

const option = computed(() => ({
  textStyle: base.value.text,
  tooltip: { trigger: 'item', ...base.value.tooltip, formatter: (p: { seriesName: string; value: number[] }) => `${p.seriesName}<br/>${p.value[0]} m · ${p.value[1]} kN` },
  legend: { top: 0, textStyle: base.value.text, icon: 'roundRect' },
  grid: { left: 8, right: 16, top: 36, bottom: 8, containLabel: true },
  xAxis: { type: 'value', name: 'Position (m)', nameLocation: 'middle', nameGap: 26, min: 0, max: Math.ceil(props.card.strokeLengthM * 10) / 10, nameTextStyle: base.value.text, ...base.value.axis },
  yAxis: { type: 'value', name: 'Load (kN)', nameTextStyle: base.value.text, ...base.value.axis },
  series: [
    {
      name: 'Surface card', type: 'line', showSymbol: false, color: base.value.dark ? '#7cc4d6' : '#2a6f97', lineStyle: { width: 2 },
      data: props.card.surface.map((p) => [p.position, p.load]),
    },
    {
      name: 'Pump card', type: 'line', showSymbol: false, color: '#f26b1d', lineStyle: { width: 2.5 },
      data: props.card.pump.map((p) => [p.position, p.load]),
    },
  ],
}))
</script>

<template>
  <v-chart :option="option" autoresize style="height: 320px" />
</template>
