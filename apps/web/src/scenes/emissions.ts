import { Color, CylinderGeometry, DoubleSide, InstancedMesh, Matrix4, Mesh, MeshLambertMaterial, Vector3 } from 'three'
import { fieldColours } from '@/lib/format'
import { bush, island, type StartScene, startScene } from './kit'
import { flare, warningParts } from './models'
import { box, lump, part, solid, type Triple, tube } from './solid'
import { approach } from './stage'
import type { FacilityState } from './state'

const TUBE = { radius: 0.95, height: 3.6, floor: 0.34 }
const PUFFS = 7

/** Each facility as a glass tube of its emissions, with a ring at its Safeguard baseline. */
export const start: StartScene<FacilityState[]> = (options) =>
  startScene(options, { look: [0, 1.85, 0], far: 17, width: options.state.length * 5.4 + 1.6, close: 11.4, yaw: 0, pitch: 0.24 }, (kit) => {
    const { c, scene, narrow } = kit
    const count = options.state.length
    const wide = count * 5.4 + 1.2
    island(kit, wide, 6.6)
    bush(kit, { x: wide - 1, z: 5.8, count: 36, size: 0.6 }, (_, z) => z < -2)
    const puffs = new InstancedMesh(solid([{ shape: lump(0.24, 1), color: c.white }]), new MeshLambertMaterial({ vertexColors: true, transparent: true, opacity: 0.7 }), count * PUFFS)
    puffs.frustumCulled = false
    scene.add(puffs)

    const items = options.state.map((f, i) => {
      const x = (i - (count - 1) / 2) * 5.4
      const colour = new Color(fieldColours[f.code] ?? '#8a949a')
      scene.add(part([
        { shape: tube(TUBE.radius + 0.22, TUBE.radius + 0.3, TUBE.floor, 28), color: c.steel, at: [x - 0.5, TUBE.floor / 2, 0] },
        { shape: tube(TUBE.radius + 0.24, TUBE.radius + 0.24, 0.07, 28), color: colour, at: [x - 0.5, TUBE.floor - 0.1, 0] },
        { shape: tube(TUBE.radius + 0.06, TUBE.radius + 0.06, 0.12, 28), color: c.steel, at: [x - 0.5, TUBE.floor + TUBE.height, 0] },
        ...[-1, 1].map((s) => ({ shape: box(0.09, TUBE.height, 0.09), color: c.steel, at: [x - 0.5 + s * (TUBE.radius + 0.08), TUBE.floor + TUBE.height / 2, -0.1] as Triple })),
        { shape: tube(0.07, 0.07, 1.5, 6), color: c.steelLight, at: [x + 0.9, 0.2, -0.6], turn: [0, 0, Math.PI / 2] },
      ]))
      const filling = (color: Color) => {
        const mesh = part([{ shape: tube(TUBE.radius - 0.06, TUBE.radius - 0.06, 1, 28).translate(0, 0.5, 0), color }])
        mesh.position.set(x - 0.5, TUBE.floor, 0)
        scene.add(mesh)
        return mesh
      }
      const ring = part([{ shape: new CylinderGeometry(TUBE.radius + 0.14, TUBE.radius + 0.14, 0.09, 28), color: c.gold }])
      const glass = new Mesh(new CylinderGeometry(TUBE.radius, TUBE.radius, TUBE.height, 28, 1, true), new MeshLambertMaterial({ color: c.glass, transparent: true, opacity: 0.25, side: DoubleSide, depthWrite: false }))
      glass.position.set(x - 0.5, TUBE.floor + TUBE.height / 2, 0)
      ring.position.set(x - 0.5, 0, 0)
      const stack = flare(c, 2.7)
      stack.model.position.set(x + 1.75, 0, -0.6)
      scene.add(ring, stack.model, glass)
      const posts = [0, 1, 2].map((n) => {
        const post = part(warningParts(c, c.warning))
        post.scale.setScalar(0.62)
        post.position.set(x + 1 + n * 0.62, 0, 1.6)
        scene.add(post)
        return post
      })
      return { x, normal: filling(colour), high: filling(c.error), ring, stack, posts, level: 0, sign: new Vector3(x - 0.5, TUBE.floor + TUBE.height + 0.35, 0), line: new Vector3(x + 1.2, 0, 1) }
    })
    let state: FacilityState[]
    let time = 1
    const matrix = new Matrix4()
    return {
      // On a phone the first two facilities fit. Turning the scene shows the others.
      centre: () => (narrow ? items[0]!.x + 2.7 : 0),
      signs: Object.fromEntries(items.flatMap((item, i) => [[options.state[i]!.code, item.sign], [`${options.state[i]!.code}-base`, item.line]])),
      set(next, first) {
        state = next
        items.forEach((item, i) => {
          const f = state[i]
          if (!f) return
          if (first) item.level = f.level
          item.normal.visible = !f.over
          item.high.visible = f.over
          item.ring.visible = f.baseline !== null
          item.ring.position.y = TUBE.floor + TUBE.height * (f.baseline ?? 0)
          item.line.y = item.ring.position.y - 0.1
          item.posts.forEach((post, n) => (post.visible = n < f.leaks))
        })
      },
      update(seconds, still) {
        time += seconds
        items.forEach((item, i) => {
          const f = state[i]
          if (!f) return
          item.level = still ? f.level : approach(item.level, f.level, 3, seconds)
          item.normal.scale.y = item.high.scale.y = Math.max(0.001, item.level * TUBE.height)
          // A facility that emits more has a bigger flame and thicker smoke.
          const size = 0.45 + 0.6 * f.level
          item.stack.burn(time + i, size)
          for (let n = 0; n < PUFFS; n++) {
            const p = (n / PUFFS + time * 0.13) % 1
            const s = size * Math.sin(p * Math.PI) * (0.5 + p)
            puffs.setMatrixAt(i * PUFFS + n, matrix.makeScale(s, s, s).setPosition(item.x + 1.75 + p * p * 1.3, 3.6 + size * 0.6 + p * 1.9, -0.6 + 0.15 * Math.sin(n * 3 + time)))
          }
        })
        puffs.instanceMatrix.needsUpdate = true
        return true
      },
    }
  })
