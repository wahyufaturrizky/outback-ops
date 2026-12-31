import { Group, Mesh, MeshLambertMaterial, Vector3 } from 'three'
import type { IncidentType } from '@/api/types'
import { bush, island, type StartScene, startScene } from './kit'
import { hop, kangaroo, personParts, plants, ute, warningParts } from './models'
import { box, lump, paint, part, plate, type Triple, tube } from './solid'
import { approach } from './stage'
import { INCIDENTS, plinths } from './state'

/** The incidents of twelve months by type. The higher the plinth, the more reports. */
export const start: StartScene<Partial<Record<IncidentType, number>>> = (options) =>
  startScene(options, (narrow) => ({ look: [0, narrow ? 1 : 1.35, 0], far: narrow ? 20 : 17.5, width: narrow ? 12.4 : 24, yaw: 0, pitch: narrow ? 0.5 : 0.24 }), (kit) => {
    const { c, scene, narrow } = kit
    // One row, or four behind three on a phone.
    const spot = (i: number): [number, number] => (narrow ? (i < 4 ? [(i - 1.5) * 3, -2.4] : [(i - 5) * 3.2, 2.2]) : [(i - 3) * 3.25, 0.3])
    island(kit, narrow ? 13 : 24.4, narrow ? 9.6 : 7)
    if (!narrow) bush(kit, { x: 23.4, z: 6.2, count: 40, size: 0.6 }, (_, z) => z < -1.9)

    const cloud = part([0, 1, 2, 3, 4].map((i) => ({ shape: lump(0.34 + (i % 2) * 0.12, 1), color: i % 2 ? c.gold : c.white, at: [(i - 2) * 0.32, 1.25 + (i % 3) * 0.2, (i % 2) * 0.24 - 0.1] as Triple })))
    const leak = part([
      { shape: tube(0.16, 0.16, 1.7, 10), color: c.steel, at: [0, 0.3, 0], turn: [0, 0, Math.PI / 2] },
      { shape: tube(0.26, 0.26, 0.16, 10), color: c.orange, at: [0, 0.3, 0], turn: [0, 0, Math.PI / 2] },
    ])
    const roo = kangaroo(c)
    const model = (...items: (Group | Mesh)[]) => {
      const group = new Group()
      group.add(...items)
      return group
    }
    const car = ute(c)
    car.model.scale.setScalar(0.6)
    car.model.rotation.set(0, 0.5, 0.12)
    const tree = new Mesh(plants(c)[0], paint())
    tree.castShadow = true
    tree.scale.setScalar(0.62)
    const models: Record<IncidentType, Group> = {
      NearMiss: model(part(warningParts(c, c.warning))),
      VehicleWildlife: model(roo),
      Spill: model(part([
        { shape: tube(0.36, 0.36, 1, 12), color: c.petrol, at: [-0.35, 0.36, -0.1], turn: [0, 0.4, Math.PI / 2] },
        { shape: tube(0.38, 0.38, 0.08, 12), color: c.orange, at: [-0.35, 0.36, -0.1], turn: [0, 0.4, Math.PI / 2] },
        { shape: tube(0.62, 0.66, 0.05, 12), color: c.black, at: [0.45, 0.03, 0.2] },
        { shape: tube(0.3, 0.33, 0.05, 10), color: c.black, at: [0.05, 0.03, 0.62] },
      ])),
      GasRelease: model(leak, cloud),
      Injury: model(part([
        ...personParts(c),
        // A white sling with a red cross.
        { shape: box(0.42, 0.16, 0.06), color: c.white, at: [0.06, 1.02, 0.24], turn: [0, 0, 0.25] },
        { shape: box(0.52, 0.52, 0.16), color: c.white, at: [0.72, 0.28, 0.15] },
        { shape: box(0.32, 0.1, 0.18), color: c.error, at: [0.72, 0.28, 0.15] },
        { shape: box(0.1, 0.32, 0.18), color: c.error, at: [0.72, 0.28, 0.15] },
      ])),
      Environmental: model(tree),
      PropertyDamage: model(car.model, part([{ shape: plate([[0, 0], [0.16, 0.3], [0.05, 0.3], [0.3, 0.75], [0.12, 0.42], [0.24, 0.42]], 0.05), color: c.error, at: [0.75, 0.9, 0.3] }])),
    }
    const top = [c.warning, c.gold, c.petrol, c.glass, c.error, c.success, c.grey]
    const items = INCIDENTS.map((type, i) => {
      const [x, z] = spot(i)
      const plinth = part([{ shape: tube(1.12, 1.2, 1, 28).translate(0, 0.5, 0), color: c.white }])
      const cap = new Mesh(tube(1.15, 1.15, 0.1, 28), new MeshLambertMaterial({ color: top[i] }))
      cap.receiveShadow = true
      plinth.position.set(x, 0, z)
      cap.position.set(x, 0, z)
      models[type].position.set(x, 0, z)
      scene.add(plinth, cap, models[type])
      return { type, plinth, cap, model: models[type], height: 0, sign: new Vector3(x, 0, z + 1.2) }
    })
    let goals: number[] = []
    let time = 0
    return {
      signs: Object.fromEntries(items.map((i) => [i.type, i.sign])),
      set(next, first) {
        goals = plinths(next).map((p) => p.height)
        if (first) items.forEach((item, i) => (item.height = goals[i]!))
      },
      update(seconds, still) {
        time += seconds
        items.forEach((item, i) => {
          item.height = still ? goals[i]! : approach(item.height, goals[i]!, 4, seconds)
          item.plinth.scale.y = item.height
          item.cap.position.y = item.height + 0.05
          item.model.position.y = item.height + 0.1
          item.sign.y = Math.max(0.05, item.height * 0.5 - 0.05)
        })
        // Two hops, then a rest. The kangaroo turns with every pair.
        const beat = (time * 1.7) % 6
        if (still) hop(roo, 0, 0)
        else {
          hop(roo, beat < 2 ? beat : 0, beat < 2 ? 0.4 : 0)
          if (beat >= 2) roo.rotation.z = 0
        }
        cloud.position.y = still ? 0 : 0.12 * Math.sin(time * 1.4)
        cloud.scale.setScalar(1 + (still ? 0 : 0.07 * Math.sin(time * 2.1)))
        return true
      },
    }
  })
