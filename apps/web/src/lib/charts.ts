import { use } from 'echarts/core'
import { CanvasRenderer } from 'echarts/renderers'
import { BarChart, LineChart, PieChart } from 'echarts/charts'
import { GridComponent, LegendComponent, MarkAreaComponent, MarkLineComponent, TooltipComponent } from 'echarts/components'
import { computed } from 'vue'
import { useTheme } from 'vuetify'

use([CanvasRenderer, BarChart, LineChart, PieChart, GridComponent, LegendComponent, MarkAreaComponent, MarkLineComponent, TooltipComponent])

/** Text, grid and tooltip colours that follow the light or dark theme, shared by every chart. */
export function useChartBase() {
  const theme = useTheme()
  return computed(() => {
    const dark = theme.current.value.dark
    const ink = dark ? '#c8d6dc' : '#3b4a52'
    const line = dark ? '#ffffff14' : '#0e3b4f14'
    return {
      dark,
      ink,
      line,
      text: { color: ink, fontFamily: 'Barlow, sans-serif' },
      tooltip: {
        backgroundColor: dark ? '#10222d' : '#ffffff',
        borderColor: dark ? '#1b3341' : '#e9e2d6',
        textStyle: { color: ink, fontFamily: 'Barlow, sans-serif' },
      },
      axis: {
        axisLine: { lineStyle: { color: line } },
        axisLabel: { color: ink },
        splitLine: { lineStyle: { color: line } },
      },
    }
  })
}
