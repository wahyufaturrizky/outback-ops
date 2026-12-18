<script setup lang="ts">
/**
 * A low-poly 3D pumpjack in TresJS, built from boxes and cylinders. It nods at the well's live strokes per minute
 * and stops when the well stops. Loaded only on the well page.
 */
import { TresCanvas } from '@tresjs/core'
import PumpjackModel from './PumpjackModel.vue'

defineProps<{ spm: number; running: boolean; dark: boolean }>()
</script>

<template>
  <div class="stage">
    <TresCanvas :clear-color="dark ? '#0f2230' : '#efe7da'" :antialias="true" :shadows="true" render-mode="always">
      <TresPerspectiveCamera :position="[4.6, 3.3, 7.4]" :look-at="[0, 1.9, 0]" :fov="40" />
      <TresHemisphereLight sky-color="#ffe2c4" ground-color="#6b3a24" :intensity="dark ? 1.6 : 2" />
      <TresDirectionalLight :position="[6, 10, 6]" :intensity="dark ? 2.2 : 2.6" cast-shadow />
      <TresDirectionalLight :position="[-6, 4, -4]" :intensity="0.5" color="#ffb37a" />
      <PumpjackModel :spm="spm" :running="running" />
      <!-- Red earth pad -->
      <TresMesh :rotation-x="-Math.PI / 2" receive-shadow>
        <TresCircleGeometry :args="[9, 48]" />
        <TresMeshStandardMaterial :color="dark ? '#7a4127' : '#c4774c'" :roughness="1" />
      </TresMesh>
    </TresCanvas>
  </div>
</template>

<style scoped>
.stage {
  height: 320px;
  border-radius: 10px;
  overflow: hidden;
}
</style>
