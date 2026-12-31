import { InstancedMesh, Matrix4, Vector3 } from 'three'
import { island, type StartScene, startScene, target } from './kit'
import { personParts } from './models'
import { box, paint, part, solid, type Triple, tube } from './solid'
import type { PodiumState } from './state'

const MOST = 7
const key = (c: import('./palette').Palette) => part([
  { shape: tube(0.22, 0.22, 0.09, 14), color: c.gold, at: [0, 0.3, 0], turn: [Math.PI / 2, 0, 0] },
  { shape: tube(0.09, 0.09, 0.11, 10), color: c.steelDark, at: [0, 0.32, 0], turn: [Math.PI / 2, 0, 0] },
  { shape: box(0.09, 0.55, 0.07), color: c.gold, at: [0, -0.1, 0] },
  ...[-0.18, -0.32].map((y) => ({ shape: box(0.17, 0.08, 0.07), color: c.gold, at: [0.1, y, 0] as Triple })),
])

/** The access model: every role on a podium as high as its permissions, with its people on top. */
export const start: StartScene<PodiumState[]> = (options) => {
  const count = options.state.length
  return startScene(options, (narrow) => ({ look: [0, narrow ? 1 : 1.5, 0], far: narrow ? 21 : 15.5, width: narrow ? 11.8 : count * 3.7 + 1, yaw: 0, pitch: narrow ? 0.66 : 0.27 }), (kit) => {
    const { c, scene, narrow, small } = kit
    const spot = (i: number): [number, number] => (narrow ? [((i % 3) - 1) * 3.8, i < 3 ? -2.7 : 2.9] : [(i - (count - 1) / 2) * 3.7, 0])
    island(kit, narrow ? 12.4 : count * 3.7 + 1, narrow ? 11 : 5.6)
    const vests = [c.grey, c.orange, c.petrol, c.success, c.gold, c.error]
    const items = options.state.map((_, i) => {
      const [x, z] = spot(i)
      const podium = part([
        { shape: tube(1.42, 1.5, 1, 6).translate(0, 0.5, 0), color: c.white },
        { shape: tube(1.46, 1.46, 0.1, 6).translate(0, 0.98, 0), color: vests[i % 6]! },
      ])
      podium.position.set(x, 0, z)
      const people = new InstancedMesh(solid(personParts(c, vests[i % 6])), paint(), MOST)
      people.castShadow = !small
      people.frustumCulled = false
      const lock = key(c)
      lock.position.set(x, 0, z)
      scene.add(podium, people, lock, target('matrix', [2.9, 3.6, 2.9], [x, 1.8, z]))
      return { x, z, podium, people, lock, height: 0, sign: new Vector3(x, 0, z + 1.5) }
    })
    let time = 0
    return {
      signs: Object.fromEntries(items.map((item, i) => [options.state[i]!.role, item.sign])),
      set(next) {
        items.forEach((item, i) => {
          const p = next[i]
          if (!p) return
          item.height = p.height
          item.podium.scale.y = p.height
          item.sign.y = Math.max(0.05, p.height * 0.5 - 0.15)
          // The person in the middle comes first, then a ring around them.
          item.people.count = Math.min(MOST, p.people ?? 1)
          for (let n = 0; n < item.people.count; n++) {
            const angle = (n - 1) * (Math.PI / 3) + Math.PI / 6
            const r = n ? 0.92 : 0
            item.people.setMatrixAt(n, new Matrix4().makeScale(0.8, 0.8, 0.8).setPosition(item.x + r * Math.cos(angle), p.height * 1.03, item.z + r * Math.sin(angle)))
          }
          item.people.instanceMatrix.needsUpdate = true
        })
      },
      update(seconds, still) {
        time += seconds
        items.forEach((item, i) => {
          item.lock.position.y = item.height + 2.1 + (still ? 0 : 0.08 * Math.sin(time * 1.6 + i))
          item.lock.rotation.y = still ? 0.4 : time * 0.9 + i
        })
        return true
      },
    }
  })
}
