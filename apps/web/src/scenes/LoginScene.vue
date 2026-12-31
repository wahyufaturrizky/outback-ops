<script setup lang="ts">
/**
 * The 3D sign-in scene. Three.js loads after the form, over a sunset that is there at once.
 * Without WebGL the flat SVG scene takes its place.
 */
import { defineAsyncComponent, onBeforeUnmount, onMounted, ref, useTemplateRef, watch } from 'vue'
import type { LoginScene } from './login'

const OutbackScene = defineAsyncComponent(() => import('./OutbackScene.vue'))

const props = withDefaults(defineProps<{ pace?: number }>(), { pace: 1 })
const host = useTemplateRef<HTMLDivElement>('host')
const status = ref<'loading' | 'live' | 'failed'>('loading')
let scene: LoginScene | null = null
let left = false

onMounted(async () => {
  try {
    const { startLogin } = await import('./login')
    if (left || !host.value) return
    scene = startLogin(host.value)
    scene?.pace(props.pace)
    status.value = scene ? 'live' : 'failed'
  } catch (error) {
    console.warn('The 3D scene could not start.', error)
    status.value = 'failed'
  }
})
watch(() => props.pace, (pace) => scene?.pace(pace))
onBeforeUnmount(() => {
  left = true
  scene?.dispose()
})
</script>

<template>
  <OutbackScene v-if="status === 'failed'" :pace="pace" />
  <div v-else ref="host" class="sunset" :class="{ live: status === 'live' }" role="img"
       aria-label="An outback oil lease at sunset: a pumpjack nods, a tanker loads at the tank battery and a kangaroo hops past with her joey." />
</template>

<style scoped>
.sunset {
  position: absolute;
  inset: 0;
  background: linear-gradient(180deg, #0d1630 0%, #2c2550 28%, #8e4245 47%, #ee8a45 60%, #d9804f 70%, #b9643a 100%);
}
.sunset :deep(canvas) {
  display: block;
  animation: rise 0.9s ease-out;
}
@keyframes rise {
  from {
    opacity: 0;
  }
}
</style>
