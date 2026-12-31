<script setup lang="ts" generic="S">
/**
 * A 3D scene that shows data of the page. It is an extra: every figure in it is also on the page as text, and
 * everything that can be clicked is also a link, a button or a row. Without WebGL only the note is left.
 */
import { computed, onBeforeUnmount, shallowRef, useTemplateRef, watch } from 'vue'
import { useTheme } from 'vuetify'
import { mdiEyeOffOutline, mdiEyeOutline, mdiInformationOutline } from '@mdi/js'
import { scenesHidden, toggleScenes } from '@/lib/scenes'
import type { SceneHandle, StartScene } from '@/scenes/kit'

export interface Sign {
  id: string
  text: string
  alert?: boolean
}
const props = withDefaults(defineProps<{
  title: string
  /** Says how to read the scene, and what is only schematic. */
  note: string
  load: () => Promise<{ start: StartScene<S> }>
  state: S
  signs: Sign[]
  height?: number
  /** Without a card and its button, for a scene that is inside a card already. */
  bare?: boolean
  pickable?: boolean
}>(), { height: 320 })
const emit = defineEmits<{ pick: [id: string] }>()

const theme = useTheme()
const host = useTemplateRef<HTMLDivElement>('host')
const layer = useTemplateRef<HTMLDivElement>('layer')
const status = shallowRef<'loading' | 'live' | 'failed'>('loading')
const open = computed(() => props.bare || !scenesHidden.value)
let scene: SceneHandle<S> | null = null
let turn = 0

function stop() {
  turn++
  scene?.dispose()
  scene = null
}

watch([host, () => theme.current.value.dark], async ([element, dark]) => {
  stop()
  if (!element) return
  const mine = turn
  status.value = 'loading'
  try {
    const { start } = await props.load()
    if (mine !== turn || !layer.value) return
    scene = start({ host: element, signs: layer.value, state: props.state, dark, onPick: props.pickable ? (id) => emit('pick', id) : undefined })
    status.value = scene ? 'live' : 'failed'
  } catch (error) {
    console.warn('The 3D scene could not start.', error)
    if (mine === turn) status.value = 'failed'
  }
}, { flush: 'post', immediate: true })

// Data is fetched again and telemetry arrives every two seconds. Only a real change reaches the scene.
watch(() => JSON.stringify([props.state, props.signs]), () => scene?.set(props.state), { flush: 'post' })
onBeforeUnmount(stop)
</script>

<template>
  <component :is="bare ? 'div' : 'v-card'" class="scene-panel">
    <div v-if="!bare" class="top">
      <div class="card-title">{{ title }}</div>
      <v-btn size="small" variant="text" :prepend-icon="open ? mdiEyeOffOutline : mdiEyeOutline" :aria-expanded="open" @click="toggleScenes">
        {{ open ? 'Hide 3D' : 'Show 3D' }}
      </v-btn>
    </div>
    <template v-if="open">
      <div v-show="status !== 'failed'" class="view" :class="{ dark: theme.current.value.dark, bare }" :style="{ height: `${height}px` }">
        <!-- Dragging sideways turns a scene, and up and down still scrolls the page. -->
        <div ref="host" class="host" aria-hidden="true" />
        <div ref="layer" class="signs" :class="{ ready: status === 'live' }" aria-hidden="true">
          <span v-for="s in signs" :key="s.id" :data-sign="s.id" class="sign" :class="{ alert: s.alert }">{{ s.text }}</span>
        </div>
      </div>
      <p class="note muted">
        <v-icon :icon="mdiInformationOutline" size="14" />
        {{ status === 'failed' ? 'This browser cannot show the 3D view. All of its figures are on this page.' : note }}
      </p>
    </template>
  </component>
</template>

<style scoped>
.top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 10px 12px 10px 0;
}
.top .card-title {
  padding-top: 0;
}
.view {
  position: relative;
  margin: 0 12px;
  border-radius: 10px;
  overflow: hidden;
  background: linear-gradient(180deg, #a9d3de 0%, #f3e2c8 78%);
}
.view.dark {
  background: linear-gradient(180deg, #0b1830 0%, #2b2a4a 60%, #6d3f45 115%);
}
.view.bare {
  margin: 0;
}
.host {
  position: absolute;
  inset: 0;
  touch-action: pan-y;
}
.host :deep(canvas) {
  display: block;
}
.signs {
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
  opacity: 0;
  transition: opacity 0.4s;
}
.signs.ready {
  opacity: 1;
}
.sign {
  position: absolute;
  top: 0;
  left: 0;
  visibility: hidden;
  padding: 2px 10px;
  border-radius: 99px;
  background: #0e3b4f;
  color: #fff;
  font: 600 0.78rem/1.45 var(--body);
  white-space: nowrap;
  box-shadow: 0 3px 10px #07273050;
}
@media (max-width: 640px) {
  .sign {
    padding: 1px 7px;
    font-size: 0.68rem;
  }
}
.sign.alert {
  background: #b3261e;
}
.note {
  display: flex;
  align-items: flex-start;
  gap: 6px;
  padding: 8px 18px 14px;
  font-size: 0.8rem;
}
.note .v-icon {
  margin-top: 2px;
}
.bare + .note,
.scene-panel:not(.v-card) .note {
  padding: 8px 0 0;
}
@media print {
  .scene-panel {
    display: none;
  }
}
</style>
