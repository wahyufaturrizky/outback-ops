// Small presentational components, written as render functions so the views stay short.
import { defineComponent, h, type PropType } from 'vue'
import { VChip, VIcon } from 'vuetify/components'
import { mdiArrowDownRight, mdiArrowUpRight } from '@mdi/js'
import { label, num, tone } from '@/lib/format'

/** A coloured chip for any status, priority or severity. */
export const StatusChip = defineComponent({
  props: { value: { type: String, required: true }, size: { type: String, default: 'small' } },
  setup: (p) => () => h(VChip, { color: tone(p.value), size: p.size, variant: 'tonal', label: true, class: 'font-weight-medium' }, () => label(p.value)),
})

/**
 * A headline number with its unit and the change against the previous period.
 * `goodWhen` says which direction is good news, so a fall in emissions shows green.
 */
export const KpiTile = defineComponent({
  props: {
    title: { type: String, required: true },
    value: { type: Number, required: true },
    unit: { type: String, default: '' },
    digits: { type: Number, default: 0 },
    previous: { type: Number as PropType<number | null>, default: null },
    goodWhen: { type: String as PropType<'up' | 'down' | 'none'>, default: 'up' },
    icon: { type: String, default: '' },
    accent: { type: String, default: 'primary' },
    note: { type: String, default: '' },
  },
  setup: (p) => () => {
    const change = p.previous ? ((p.value - p.previous) / p.previous) * 100 : null
    const good = change == null || p.goodWhen === 'none' ? null : (change >= 0) === (p.goodWhen === 'up')
    return h('div', { class: 'kpi', style: `--accent: rgb(var(--v-theme-${p.accent}))` }, [
      h('div', { class: 'kpi-top' }, [
        h('span', { class: 'kpi-title' }, p.title),
        p.icon ? h(VIcon, { icon: p.icon, size: 20, color: p.accent }) : null,
      ]),
      h('div', { class: 'kpi-value' }, [h('span', num(p.value, p.digits)), p.unit ? h('small', p.unit) : null]),
      h('div', { class: 'kpi-foot' }, [
        change != null
          ? h('span', { class: ['kpi-change', good === null ? '' : good ? 'good' : 'bad'] }, [
              h(VIcon, { icon: change >= 0 ? mdiArrowUpRight : mdiArrowDownRight, size: 16 }),
              `${Math.abs(change).toFixed(1)}%`,
            ])
          : null,
        h('span', { class: 'muted' }, p.note || (change != null ? 'vs 7-day average' : '')),
      ]),
    ])
  },
})

/** A tiny line of recent values. */
export const Sparkline = defineComponent({
  props: { values: { type: Array as PropType<number[]>, required: true }, color: { type: String, default: 'currentColor' }, width: { type: Number, default: 120 }, height: { type: Number, default: 28 } },
  setup: (p) => () => {
    if (p.values.length < 2) return h('svg', { width: p.width, height: p.height })
    const min = Math.min(...p.values)
    const max = Math.max(...p.values)
    const span = max - min || 1
    const points = p.values.map((v, i) => `${(i / (p.values.length - 1)) * p.width},${p.height - 2 - ((v - min) / span) * (p.height - 4)}`).join(' ')
    return h('svg', { width: p.width, height: p.height, viewBox: `0 0 ${p.width} ${p.height}`, 'aria-hidden': 'true' }, [
      h('polyline', { points, fill: 'none', stroke: p.color, 'stroke-width': 1.8, 'stroke-linejoin': 'round', 'stroke-linecap': 'round' }),
    ])
  },
})

/** The page title row, with room for actions on the right. */
export const PageHeader = defineComponent({
  props: { title: { type: String, required: true }, subtitle: { type: String, default: '' } },
  setup: (p, { slots }) => () =>
    h('header', { class: 'page-header' }, [
      h('div', [h('h1', { class: 'display text-display-small' }, p.title), p.subtitle ? h('p', { class: 'muted mt-1' }, p.subtitle) : null]),
      h('div', { class: 'd-flex ga-2 flex-wrap' }, slots.default?.()),
    ]),
})
