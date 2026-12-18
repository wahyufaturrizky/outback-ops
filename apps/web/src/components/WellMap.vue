<script setup lang="ts">
/** Wells across Australia on a MapLibre map. Free CARTO tiles, no API key. Click a well to open it. */
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useTheme } from 'vuetify'
import { Map as MapLibre, NavigationControl, Popup, setWorkerUrl, type GeoJSONSource } from 'maplibre-gl'
import workerUrl from 'maplibre-gl/dist/maplibre-gl-worker.mjs?url'
import 'maplibre-gl/dist/maplibre-gl.css'
import type { WellRow } from '@/api/types'
import { label } from '@/lib/format'

// MapLibre finds its worker next to its own file, which Vite's bundling moves. Point to it directly.
setWorkerUrl(workerUrl)

const props = withDefaults(defineProps<{ wells: WellRow[]; height?: string; focus?: [number, number] | null }>(), { height: '420px', focus: null })

const el = ref<HTMLDivElement>()
const router = useRouter()
const theme = useTheme()
let map: MapLibre | undefined

const style = (dark: boolean) =>
  `https://basemaps.cartocdn.com/gl/${dark ? 'dark-matter' : 'positron'}-gl-style/style.json`

const colours: Record<string, string> = { Producing: '#2e7d5b', Alarm: '#e0412d', Maintenance: '#e0a100', ShutIn: '#8a949a' }

function geojson(): GeoJSON.FeatureCollection {
  return {
    type: 'FeatureCollection',
    features: props.wells.map((w) => ({
      type: 'Feature',
      geometry: { type: 'Point', coordinates: [w.lng, w.lat] },
      properties: { id: w.id, code: w.code, status: w.status, colour: colours[w.status], field: `${w.fieldName}, ${w.basin}`, lift: label(w.lift), oil: w.oilBbl, gas: w.gasGj },
    })),
  }
}

function addLayers() {
  if (!map) return
  map.addSource('wells', { type: 'geojson', data: geojson() })
  map.addLayer({
    id: 'wells-halo', type: 'circle', source: 'wells', filter: ['==', ['get', 'status'], 'Alarm'],
    paint: { 'circle-radius': 16, 'circle-color': '#e0412d', 'circle-opacity': 0.22 },
  })
  map.addLayer({
    id: 'wells', type: 'circle', source: 'wells',
    paint: {
      'circle-radius': ['interpolate', ['linear'], ['zoom'], 3, 5, 8, 9],
      'circle-color': ['get', 'colour'],
      'circle-stroke-color': '#ffffff',
      'circle-stroke-width': 1.5,
    },
  })
}

onMounted(() => {
  const m = (map = new MapLibre({
    container: el.value!,
    style: style(theme.current.value.dark),
    bounds: props.focus ? undefined : [[112, -39], [154, -11]],
    center: props.focus ?? undefined,
    zoom: props.focus ? 8 : undefined,
    attributionControl: { compact: true },
    cooperativeGestures: true,
  }))
  m.addControl(new NavigationControl({ showCompass: false }), 'top-right')
  // A theme change swaps the base style and drops our layers, so add them again.
  m.on('style.load', () => !m.getSource('wells') && addLayers())

  const popup = new Popup({ closeButton: false, closeOnClick: false, offset: 10 })
  m.on('mouseenter', 'wells', (e) => {
    m.getCanvas().style.cursor = 'pointer'
    const f = e.features?.[0]
    if (!f) return
    const p = f.properties as Record<string, string | number>
    popup
      .setLngLat((f.geometry as GeoJSON.Point).coordinates as [number, number])
      .setHTML(`<strong>${p.code}</strong> · ${p.status}<br/><small>${p.field} · ${p.lift}</small><br/><small>${p.oil} bbl/d oil · ${p.gas} GJ/d gas</small>`)
      .addTo(m)
  })
  m.on('mouseleave', 'wells', () => {
    m.getCanvas().style.cursor = ''
    popup.remove()
  })
  m.on('click', 'wells', (e) => {
    const id = e.features?.[0]?.properties?.id
    if (id) router.push({ name: 'well', params: { id } })
  })
})

watch(() => props.wells, () => (map?.getSource('wells') as GeoJSONSource | undefined)?.setData(geojson()))
watch(() => theme.current.value.dark, (dark) => map?.setStyle(style(dark)))
onBeforeUnmount(() => map?.remove())
</script>

<template>
  <div ref="el" class="map" :style="{ height }" role="region" aria-label="Map of wells" />
</template>

<style scoped>
.map {
  width: 100%;
  border-radius: 10px;
  overflow: hidden;
}
:deep(.maplibregl-popup-content) {
  font-family: var(--body);
  color: #14202a;
  border-radius: 8px;
  padding: 8px 12px;
}
</style>
