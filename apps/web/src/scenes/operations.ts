import { InstancedMesh, Matrix4, Vector3 } from 'three'
import { bush, island, place, type StartScene, startScene, target } from './kit'
import { boomGate, crateParts, flare, personParts, pumpjack, shed, tankParts, tanker, warningParts } from './models'
import { box, paint, part, solid, type Triple, tube } from './solid'
import { type OperationsState, share } from './state'

const WELLS: [number, number][] = [[-12.4, -2.6], [-8.6, -2.6], [-12.4, 0.4], [-8.6, 0.4]]
const ROAD = 3.6
const TANK = { radius: 1.15, height: 2.5 }

/** The dashboard: one lease that stands for the whole business, with a place for every menu. */
export const start: StartScene<OperationsState> = (options) =>
  startScene(options, { look: [0, 0.9, 0], far: 22.5, width: 31, close: 14, yaw: 0, pitch: 0.42 }, (kit) => {
    const { c, scene, small } = kit
    island(kit, 34, 11.4)
    const ground = part([
      { shape: box(33.96, 0.04, 1.9), color: c.road, at: [0, 0, ROAD] },
      ...Array.from({ length: 14 }, (_, i) => ({ shape: box(1.1, 0.02, 0.08), color: c.white, at: [(i - 6.5) * 2.4, 0.03, ROAD] as Triple })),
      { shape: box(8.6, 0.03, 6.2), color: c.earthLight, at: [-10.7, 0, -1] },
      { shape: box(6.4, 0.03, 4), color: c.earthLight, at: [-2.5, 0, -0.6] },
      { shape: box(5.6, 0.03, 4.2), color: c.earthLight, at: [4.2, 0, -0.4] },
      { shape: box(4, 0.03, 4), color: c.earthLight, at: [9, 0, -0.4] },
    ])
    ground.castShadow = false
    scene.add(ground)
    bush(kit, { x: 32.6, z: 10.4, count: small ? 40 : 70, size: 0.55 }, (x, z) => (z < -3.7 && x > -6 && x < 13.6) || z < -4.7)

    const jacks = WELLS.map(([x, z]) => {
      const jack = pumpjack(c)
      scene.add(place([jack.model], [x + 0.1, 0.02, z], 0.46))
      return jack
    })
    const posts = WELLS.map(([x, z]) => {
      const post = part(warningParts(c))
      post.position.set(x - 1.5, 0, z + 0.9)
      scene.add(post)
      return post
    })

    // Two tanks with an open front, so the level of the oil can be seen.
    const oil = part([-3.9, -1.1].map((x) => ({ shape: box(0.42, 1, 0.1).translate(0, 0.5, 0), color: c.orange, at: [x, 0, TANK.radius - 0.6] as Triple })))
    scene.add(part([
      ...tankParts(c, TANK.radius, TANK.height, -3.9, -0.6),
      ...tankParts(c, TANK.radius, TANK.height, -1.1, -0.6),
      ...[-3.9, -1.1].map((x) => ({ shape: box(0.54, TANK.height * 0.7, 0.08), color: c.steelDark, at: [x, TANK.height * 0.35 + 0.05, TANK.radius - 0.62] as Triple })),
      { shape: tube(0.07, 0.07, 3.4, 6), color: c.steelLight, at: [-5.6, 0.2, -0.6], turn: [0, 0, Math.PI / 2] },
    ]), oil)

    const crates = new InstancedMesh(solid(crateParts(c)), paint(), 12)
    crates.castShadow = !small
    crates.frustumCulled = false
    for (let i = 0; i < 12; i++) crates.setMatrixAt(i, new Matrix4().makeTranslation(2.9 + (i % 4) * 0.74, 0.04 + Math.floor(i / 8) * 0.52, 1.05 + (Math.floor(i / 4) % 2) * 0.74))
    scene.add(place([shed(c)], [4.2, 0, -1.6]), crates)

    const gate = boomGate(c, 2.6)
    scene.add(place([gate.model], [7.9, 0, 0.2]))
    const crew = new InstancedMesh(solid(personParts(c)), paint(), 6)
    crew.castShadow = !small
    crew.frustumCulled = false
    for (let i = 0; i < 6; i++) crew.setMatrixAt(i, new Matrix4().makeTranslation(8.9 + (i % 3) * 0.75, 0, -0.9 + Math.floor(i / 3) * 1.1))
    scene.add(crew)

    // The safety board, and the flare that stands for emissions.
    scene.add(part([
      { shape: box(2.3, 1.5, 0.1), color: c.success, at: [13.3, 1.45, 1.5] },
      { shape: box(0.3, 0.95, 0.14), color: c.white, at: [13.3, 1.45, 1.51] },
      { shape: box(0.95, 0.3, 0.14), color: c.white, at: [13.3, 1.45, 1.51] },
      ...[-0.9, 0.9].map((x) => ({ shape: box(0.1, 1.4, 0.1), color: c.steelLight, at: [13.3 + x, 0.7, 1.44] as Triple })),
    ]))
    const stack = flare(c, 3.3)
    stack.model.position.set(15.2, 0, -2.6)
    const truck = tanker(c)
    truck.model.scale.setScalar(0.62)
    truck.model.position.set(0, 0.03, ROAD)
    scene.add(stack.model, truck.model)

    scene.add(
      target('/wells', [8.6, 2.4, 6.2], [-10.7, 1.2, -1]),
      target('/work-orders', [5.4, 3, 4.4], [4.2, 1.5, -0.4]),
      target('/permits', [4, 2, 3.6], [9, 1, 0]),
      target('/hse', [2.5, 2.2, 0.9], [13.3, 1.1, 1.5]),
      target('/emissions', [1.9, 5, 1.9], [15.2, 2.5, -2.6]),
    )

    let state: OperationsState
    let time = 2
    let nodding = 0
    return {
      centre: () => -6.6,
      signs: {
        '/wells': new Vector3(-10.7, 2.7, -2.2),
        oil: new Vector3(-2.5, 3.1, -0.6),
        '/work-orders': new Vector3(4.2, 3.4, -1.6),
        '/permits': new Vector3(8.8, 2, 0.4),
        '/hse': new Vector3(13.3, 2.3, 1.5),
        '/emissions': new Vector3(15, 4.9, -2.6),
      },
      set(next) {
        state = next
        nodding = share(WELLS.length, state.producing, state.wells)
        oil.scale.y = TANK.height * 0.7 * state.oil
        oil.position.set(0, 0.06, 0.02)
        crates.count = Math.min(12, state.workOrders)
        crew.count = Math.min(6, state.permits)
        gate.open(state.permits ? 1 : 0)
        posts.forEach((post, i) => (post.visible = i < state.alarms))
      },
      update(seconds) {
        time += seconds
        jacks.forEach((jack, i) => jack.pose(i < nodding ? time * 1.3 + i * 1.7 : 0.6))
        stack.burn(time, 0.9)
        const driven = (time * 2.2) % 44
        truck.model.position.x = driven - 22
        // The truck comes from beyond the edge of the land, so it grows in and shrinks out.
        truck.model.scale.setScalar(0.62 * Math.min(1, Math.max(0.001, (16.8 - Math.abs(driven - 22)) / 1.4)))
        truck.roll(driven / 0.62)
        return true
      },
    }
  })
