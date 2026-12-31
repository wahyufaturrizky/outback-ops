import { InstancedMesh, Matrix4, Vector3 } from 'three'
import type { WorkOrderStatus } from '@/api/types'
import { bush, island, place, type StartScene, startScene } from './kit'
import { boomGate, crateParts, personParts, pumpjack, shed, ute } from './models'
import { bar, box, paint, part, plate, solid, type Triple } from './solid'
import { type StageName, STAGES, stageX, uteStage } from './state'

export interface OrdersState {
  counts: Record<string, number>
  /** The status of the work order that is open, if any. */
  selected?: WorkOrderStatus
}
const MOST = 18

/** The way of a work order: raised, reviewed, approved, in progress, completed. One crate is one work order. */
export const start: StartScene<OrdersState> = (options) =>
  startScene(options, { look: [0, 0.9, 0.2], far: 19, width: 28, close: 9, yaw: 0, pitch: 0.42 }, (kit) => {
    const { c, scene, small } = kit
    island(kit, 28.6, 9.4)
    bush(kit, { x: 27.4, z: 8.6, count: 50, size: 0.55 }, (_, z) => z < -3.3)
    const ground = part([
      { shape: box(28.56, 0.04, 1.7), color: c.road, at: [0, 0, 1] },
      ...STAGES.map((s) => ({ shape: box(4.4, 0.03, 2.9), color: c.earthLight, at: [stageX(s), 0, -1.5] as Triple })),
      // Arrows on the road show the way.
      ...[-1.5, -0.5, 0.5, 1.5].map((i) => ({ shape: plate([[-0.3, -0.35], [0.35, 0], [-0.3, 0.35]], 0.02).rotateX(-Math.PI / 2), color: c.white, at: [i * 5.4, 0.035, 1] as Triple })),
    ])
    ground.castShadow = false
    scene.add(ground)

    const at = (s: StageName, dx: number, z: number): Triple => [stageX(s) + dx, 0.02, z]
    // Raised: a report on a notice board.
    scene.add(part([
      ...[-0.7, 0.7].map((x) => ({ shape: box(0.1, 1.9, 0.1), color: c.wood, at: [stageX('Raised') + x, 0.95, -2.5] as Triple })),
      { shape: box(1.8, 1.1, 0.1), color: c.petrol, at: [stageX('Raised'), 1.45, -2.45] },
      ...[-0.5, 0.05, 0.55].map((x, i) => ({ shape: box(0.42, 0.56, 0.04), color: i === 1 ? c.gold : c.white, at: [stageX('Raised') + x, 1.5 - (i % 2) * 0.1, -2.37] as Triple })),
      // Reviewed: an engineer's desk with a pump card on the screen.
      { shape: box(1.9, 0.08, 0.8), color: c.wood, at: [stageX('Reviewed') - 0.2, 0.85, -2.3] },
      ...[-1, 0.6].map((x) => ({ shape: box(0.1, 0.84, 0.7), color: c.steel, at: [stageX('Reviewed') + x, 0.42, -2.3] as Triple })),
      { shape: box(1.05, 0.68, 0.07), color: c.steelDark, at: [stageX('Reviewed') - 0.2, 1.4, -2.4] },
      { shape: box(0.93, 0.56, 0.08), color: c.glass, at: [stageX('Reviewed') - 0.2, 1.4, -2.39] },
      { shape: bar([-0.3, -0.12, 0], [0.25, 0.12, 0], 0.025), color: c.orange, at: [stageX('Reviewed') - 0.2, 1.4, -2.33] },
      // Approved: a big tick.
      { shape: bar([-0.45, 1.45, 0], [-0.12, 1.1, 0], 0.13), color: c.success, at: [stageX('Approved') - 0.4, 0, -2.5] },
      { shape: bar([-0.14, 1.1, 0], [0.55, 1.95, 0], 0.13), color: c.success, at: [stageX('Approved') - 0.4, 0, -2.5] },
      { shape: box(0.12, 1.1, 0.12), color: c.steelLight, at: [stageX('Approved') - 0.5, 0.55, -2.5] },
      // Completed: a flag.
      { shape: box(0.07, 2.4, 0.07), color: c.steelLight, at: [stageX('Completed') + 2.3, 1.2, -0.7] },
      { shape: plate([[0, 0], [0.9, 0.25], [0, 0.5]], 0.05), color: c.success, at: [stageX('Completed') + 2.3, 1.85, -0.7] },
    ]))
    scene.add(place([part(personParts(c, c.gold))], at('Raised', 1.35, -2.2), 0.95), place([part(personParts(c, c.petrol, c.gold))], at('Reviewed', 1.25, -2.2), 0.95), place([part(personParts(c, c.success))], at('Approved', 1, -2.3), 0.95))
    const gate = boomGate(c, 2.1)
    scene.add(place([gate.model], [stageX('Approved') + 2.4, 0, 1]))
    const jack = pumpjack(c)
    scene.add(place([jack.model], at('InProgress', 0, -2.1), 0.44), place([part(personParts(c))], at('InProgress', 1.9, -1.1), 0.95, -0.7))
    scene.add(place([shed(c)], at('Completed', -0.2, -2), 0.72))

    // The first crate of every stage stands at the same place, so the piles can be compared.
    const crates = new InstancedMesh(solid(crateParts(c)), paint(), STAGES.length * MOST)
    crates.castShadow = !small
    crates.frustumCulled = false
    scene.add(crates)
    const truck = ute(c)
    truck.model.position.set(0, 0.03, 1)
    scene.add(truck.model)

    const ends = STAGES.map((s) => [s, new Vector3(stageX(s), 2.7, -2.1)] as const)
    let goal = 0
    let gateGoal = 0
    let x = 0
    let time = 0
    let working = false
    return {
      centre: () => x,
      signs: Object.fromEntries(ends),
      set({ counts, selected }, first) {
        const stage = uteStage(counts, selected)
        goal = stageX(stage)
        gateGoal = STAGES.indexOf(stage) > 2 ? 1 : 0
        if (first) x = goal
        working = (counts.InProgress ?? 0) > 0
        let n = 0
        for (const s of STAGES)
          for (let i = 0; i < Math.min(MOST, counts[s] ?? 0); i++)
            crates.setMatrixAt(n++, new Matrix4().makeTranslation(stageX(s) - 1.7 + (i % 6) * 0.68, 0.02 + Math.floor(i / 12) * 0.52, -0.95 + (Math.floor(i / 6) % 2) * 0.68))
        crates.count = n
        crates.instanceMatrix.needsUpdate = true
      },
      update(seconds, still) {
        x = still ? goal : x + Math.sign(goal - x) * Math.min(Math.abs(goal - x), seconds * 4.5)
        truck.model.position.x = x
        truck.model.rotation.y = goal < x ? Math.PI : 0
        truck.roll(goal < x ? -x : x)
        gate.open(gateGoal || Math.abs(x - stageX('Approved') - 2.4) < 2.6 ? 1 : 0)
        if (working) time += seconds
        jack.pose(time * 1.3 + 0.6)
        return working || x !== goal
      },
    }
  })
