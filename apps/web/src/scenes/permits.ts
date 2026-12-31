import { Mesh, type MeshLambertMaterial, Vector3 } from 'three'
import type { PermitRow, PermitStatus } from '@/api/types'
import { bush, island, place, type StartScene, startScene, target } from './kit'
import { boomGate, personParts, tankParts, wellhead } from './models'
import { bar, box, lump, type Part, part, plate, solid, type Triple, tube } from './solid'
import { permitPeople, WORKPLACES } from './state'

const FENCE = 0.4

/** The site gate: people wait for the check and the approval, and only an active permit lets them work inside. */
export const start: StartScene<Pick<PermitRow, 'id' | 'type' | 'status'>[]> = (options) =>
  startScene(options, { look: [1.2, 0.8, 0], far: 19.5, width: 26.8, close: 14.5, yaw: 0, pitch: 0.44 }, (kit) => {
    const { c, scene } = kit
    island(kit, 26.6, 9.6)
    bush(kit, { x: 25.4, z: 8.8, count: 46, size: 0.55 }, (x, z) => z < -3.8 || (x < -1 && z < -2.7))
    const W = WORKPLACES
    const fence = (z1: number, z2: number): Part[] => {
      const posts = Math.round((z2 - z1) / 0.9)
      return [
        ...Array.from({ length: posts + 1 }, (_, i) => ({ shape: box(0.07, 1.2, 0.07), color: c.steelLight, at: [FENCE, 0.6, z1 + ((z2 - z1) * i) / posts] as Triple })),
        ...[0.35, 0.75, 1.12].map((y) => ({ shape: box(0.04, 0.05, z2 - z1), color: c.steelLight, at: [FENCE, y, (z1 + z2) / 2] as Triple })),
      ]
    }
    const ground = part([
      { shape: box(11.8, 0.04, 2.6), color: c.road, at: [-6, 0, 0.15] },
      { shape: box(12.2, 0.03, 8.2), color: c.earthLight, at: [6.8, 0, 0] },
      ...[-6.7, -3.2].map((x) => ({ shape: box(0.12, 0.02, 2.5), color: c.white, at: [x, 0.04, 0.15] as Triple })),
      // The hole of the excavation.
      { shape: box(1.5, 0.02, 0.9), color: c.steelDark, at: [W.Excavation.x, 0.03, W.Excavation.z] },
    ])
    ground.castShadow = false
    scene.add(ground, part([
      ...fence(-4.4, -1.6),
      ...fence(1.9, 4.4),
      // HSE's table with the gas detector.
      { shape: box(0.9, 0.08, 0.5), color: c.wood, at: [-3.9, 0.8, -1.7] },
      ...[-4.25, -3.55].map((x) => ({ shape: box(0.08, 0.8, 0.4), color: c.steel, at: [x, 0.4, -1.7] as Triple })),
      { shape: box(0.3, 0.45, 0.16), color: c.gold, at: [-3.9, 1.06, -1.7] },
      { shape: box(0.2, 0.14, 0.18), color: c.glass, at: [-3.9, 1.16, -1.7] },
      // Hot work: a pipe on trestles.
      { shape: bar([W.HotWork.x - 1, 0.75, W.HotWork.z], [W.HotWork.x + 1, 0.75, W.HotWork.z], 0.16, 0.16, 10), color: c.steel },
      ...[-0.7, 0.7].map((x) => ({ shape: box(0.12, 0.62, 0.5), color: c.wood, at: [W.HotWork.x + x, 0.31, W.HotWork.z] as Triple })),
      // Cold work: a red tool box.
      { shape: box(0.9, 0.5, 0.5), color: c.error, at: [W.ColdWork.x, 0.27, W.ColdWork.z] },
      { shape: bar([W.ColdWork.x - 0.25, 0.62, W.ColdWork.z], [W.ColdWork.x + 0.25, 0.62, W.ColdWork.z], 0.04), color: c.steelDark },
      // Confined space: a tank with an open manhole.
      ...tankParts(c, 1.05, 1.9, W.ConfinedSpace.x, W.ConfinedSpace.z - 1.2),
      { shape: tube(0.36, 0.36, 0.1, 14), color: c.steelDark, at: [W.ConfinedSpace.x, 0.62, W.ConfinedSpace.z - 0.17], turn: [Math.PI / 2, 0, 0] },
      // Electrical isolation: a locked cabinet.
      { shape: box(0.9, 1.35, 0.5), color: c.petrol, at: [W.ElectricalIsolation.x, 0.68, W.ElectricalIsolation.z] },
      { shape: plate([[-0.02, 0.32], [0.16, 0.32], [0.06, 0.08], [0.18, 0.08], [-0.1, -0.32], [-0.02, -0.04], [-0.14, -0.04]], 0.04), color: c.gold, at: [W.ElectricalIsolation.x, 0.85, W.ElectricalIsolation.z + 0.26] },
      // Working at height: a scaffold.
      ...[-0.9, 0.9].flatMap((x) => [-0.5, 0.5].map((z) => ({ shape: box(0.08, 2.5, 0.08), color: c.gold, at: [W.WorkingAtHeight.x + x, 1.25, W.WorkingAtHeight.z + z] as Triple }))),
      ...[1.1, 2.1].map((y) => ({ shape: box(1.95, 0.08, 1.1), color: c.wood, at: [W.WorkingAtHeight.x, y, W.WorkingAtHeight.z] as Triple })),
      { shape: bar([W.WorkingAtHeight.x - 0.9, 0.1, W.WorkingAtHeight.z + 0.5], [W.WorkingAtHeight.x + 0.9, 1.1, W.WorkingAtHeight.z + 0.5], 0.03), color: c.gold },
      // Excavation: the soil beside the hole.
      { shape: tube(0.1, 0.75, 0.6, 9), color: c.earthDeep, at: [W.Excavation.x + 1.4, 0.3, W.Excavation.z - 0.2] },
    ]))
    scene.add(place([wellhead(c)], [6.9, 0, -1.5], 1.05))
    const gate = boomGate(c, 3)
    gate.model.position.set(FENCE, 0, 0.15)
    scene.add(gate.model)

    const vests: Partial<Record<PermitStatus, MeshLambertMaterial['color']>> = { Requested: c.gold, HseChecked: c.glass, Approved: c.petrol, Active: c.success }
    const shapes = Object.fromEntries(Object.entries(vests).map(([status, vest]) => [status, solid(personParts(c, vest))]))
    const sparks = part([0, 1, 2, 3, 4].map((i) => ({ shape: lump(0.05), color: c.gold, at: [Math.sin(i * 2.2) * 0.28, 0.1 + (i % 3) * 0.13, 0.12 + Math.cos(i * 3) * 0.16] as Triple })), false)
    sparks.position.set(W.HotWork.x, 0.8, W.HotWork.z)
    scene.add(sparks)

    let people: Mesh[] = []
    let hot = false
    let time = 0
    const drop = () => people.forEach((p) => {
      scene.remove(p)
      p.traverse((o) => o instanceof Mesh && (o.material as MeshLambertMaterial).dispose())
    })
    return {
      centre: () => -1.4,
      signs: { requested: new Vector3(-8.7, 2.3, 0), checked: new Vector3(-5.1, 2.3, 0), approved: new Vector3(-1.7, 2.3, 0), active: new Vector3(6.9, 3.4, -1.5) },
      set(next) {
        drop()
        people = permitPeople(next).map((p, i) => {
          const person = part([])
          person.geometry.dispose()
          person.geometry = shapes[p.status]!
          person.position.set(p.x, 0.02, p.z)
          person.rotation.y = p.status === 'Active' ? Math.PI + (i % 3 - 1) * 0.3 : Math.PI / 2 - 0.5
          person.add(target(p.id, [0.8, 1.9, 0.8], [0, 0.95, 0]))
          scene.add(person)
          return person
        })
        const active = next.filter((p) => p.status === 'Active')
        gate.open(active.length ? 1 : 0)
        hot = active.some((p) => p.type === 'HotWork')
        sparks.visible = hot
      },
      update(seconds) {
        if (hot) {
          time += seconds
          sparks.scale.setScalar(0.7 + 0.6 * Math.abs(Math.sin(time * 21)))
          sparks.rotation.y = time * 9
        }
        return hot
      },
    }
  })
