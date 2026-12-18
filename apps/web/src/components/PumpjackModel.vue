<script setup lang="ts">
import { shallowRef } from 'vue'
import { useLoop } from '@tresjs/core'
import type { Group, Mesh } from 'three'

const props = defineProps<{ spm: number; running: boolean }>()

const beam = shallowRef<Group>()
const crank = shallowRef<Group>()
const rod = shallowRef<Mesh>()
const pitman = shallowRef<Mesh>()

let angle = 0
const { onBeforeRender } = useLoop()

// Same kinematics as the sign-in scene: the crank turns, the beam rocks, the polished rod follows the horsehead.
onBeforeRender(({ delta }) => {
  if (props.running) angle += delta * (props.spm / 60) * Math.PI * 2
  // The crank pin sits 0.55 out; a 2 m tail swings the same distance at 0.27 rad, so the pitman stays one length.
  const tilt = -0.27 * Math.sin(angle)
  if (beam.value) beam.value.rotation.z = -tilt
  if (crank.value) crank.value.rotation.z = -angle
  // The rod hangs from the horsehead's lower edge, 2.8 m in front of the saddle.
  if (rod.value) rod.value.position.y = 1.55 + Math.sin(tilt) * 2.8
  if (pitman.value) {
    // The pitman hangs between the crank pin and the beam tail.
    const pinX = 2.3 - 0.55 * Math.cos(-angle)
    const pinY = 1.35 - 0.55 * Math.sin(-angle)
    const tailX = 2.0 * Math.cos(-tilt)
    const tailY = 3.4 + 2.0 * Math.sin(-tilt)
    pitman.value.position.set((pinX + tailX) / 2, (pinY + tailY) / 2, 0.42)
    pitman.value.rotation.z = Math.atan2(tailY - pinY, tailX - pinX) - Math.PI / 2
    pitman.value.scale.y = Math.hypot(tailX - pinX, tailY - pinY)
  }
})

const steel = '#2f444f'
const orange = '#f26b1d'
</script>

<template>
  <TresGroup :position="[-0.4, 0, 0]">
    <!-- Skid -->
    <TresMesh :position="[0.4, 0.1, 0]" cast-shadow receive-shadow>
      <TresBoxGeometry :args="[6.6, 0.2, 1.4]" />
      <TresMeshStandardMaterial color="#1d2930" :metalness="0.4" :roughness="0.6" />
    </TresMesh>
    <!-- Samson post: an A-frame -->
    <TresMesh v-for="side in [-1, 1]" :key="side" :position="[side * 0.42, 1.75, 0]" :rotation-z="side * 0.13" cast-shadow>
      <TresBoxGeometry :args="[0.2, 3.35, 0.5]" />
      <TresMeshStandardMaterial :color="steel" :metalness="0.5" :roughness="0.5" />
    </TresMesh>
    <!-- Walking beam, horsehead and tail, pivoting on the saddle -->
    <TresGroup ref="beam" :position="[0, 3.4, 0]">
      <TresMesh cast-shadow>
        <TresBoxGeometry :args="[5, 0.32, 0.36]" />
        <TresMeshStandardMaterial color="#24343d" :metalness="0.5" :roughness="0.45" />
      </TresMesh>
      <!-- Horsehead -->
      <TresMesh :position="[-2.62, -0.32, 0]" cast-shadow>
        <TresBoxGeometry :args="[0.42, 1.45, 0.46]" />
        <TresMeshStandardMaterial :color="orange" :roughness="0.45" />
      </TresMesh>
      <TresMesh :rotation-x="Math.PI / 2">
        <TresCylinderGeometry :args="[0.16, 0.16, 0.9, 16]" />
        <TresMeshStandardMaterial color="#55707e" />
      </TresMesh>
    </TresGroup>
    <!-- Gearbox and crank with counterweights -->
    <TresMesh :position="[2.3, 0.75, 0]" cast-shadow>
      <TresBoxGeometry :args="[1, 1.1, 0.8]" />
      <TresMeshStandardMaterial color="#26353e" :metalness="0.4" :roughness="0.5" />
    </TresMesh>
    <TresGroup ref="crank" :position="[2.3, 1.35, 0.5]">
      <TresMesh :position="[-0.3, 0, 0]" cast-shadow>
        <TresBoxGeometry :args="[0.95, 0.6, 0.14]" />
        <TresMeshStandardMaterial :color="orange" :roughness="0.5" />
      </TresMesh>
    </TresGroup>
    <TresMesh ref="pitman" cast-shadow>
      <TresBoxGeometry :args="[0.12, 1, 0.12]" />
      <TresMeshStandardMaterial :color="steel" :metalness="0.5" />
    </TresMesh>
    <!-- Wellhead and polished rod -->
    <TresMesh :position="[-2.8, 0.45, 0]" cast-shadow>
      <TresCylinderGeometry :args="[0.2, 0.26, 0.7, 16]" />
      <TresMeshStandardMaterial color="#3c4a52" :metalness="0.6" :roughness="0.4" />
    </TresMesh>
    <TresMesh ref="rod" :position="[-2.8, 1.55, 0]">
      <TresCylinderGeometry :args="[0.04, 0.04, 1.6, 8]" />
      <TresMeshStandardMaterial color="#d6dde0" :metalness="0.9" :roughness="0.2" />
    </TresMesh>
    <!-- Prime mover -->
    <TresMesh :position="[3.3, 0.5, 0]" cast-shadow>
      <TresBoxGeometry :args="[0.7, 0.6, 0.6]" />
      <TresMeshStandardMaterial color="#33454f" />
    </TresMesh>
  </TresGroup>
</template>
