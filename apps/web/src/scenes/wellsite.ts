import { DoubleSide, InstancedMesh, Matrix4, Mesh, MeshLambertMaterial, Vector3 } from 'three'
import type { LiftType, WellType } from '@/api/types'
import { bush, island, type StartScene, startScene } from './kit'
import { wellhead } from './models'
import { box, lump, part, solid, tube } from './solid'

export interface WellsiteState {
  lift: LiftType
  type: WellType
  running: boolean
}
const BOTTOM = -4.6
const DROPS = 16

/** A well without a pumpjack, cut open: the valves on top, the tubing, and what brings the fluid up. */
export const start: StartScene<WellsiteState> = (options) =>
  startScene(options, { look: [0, -0.9, 0], far: 17, width: 10, yaw: 0.25, pitch: 0.12 }, (kit) => {
    const { c, scene } = kit
    const { lift, type } = options.state
    island(kit, 9.6, 5)
    bush(kit, { x: 8.8, z: 4.2, count: 16, size: 0.6 }, (x, z) => z < -0.9 && Math.abs(x) > 1.2)
    const top = wellhead(c)
    top.scale.setScalar(0.95)
    // The ground behind the well, in layers. The lowest one holds the oil or gas.
    scene.add(top, part([
      { shape: box(5.4, 1.5, 0.5), color: c.rock, at: [0, -1.8, -0.75] },
      { shape: box(5.4, 1.3, 0.5), color: c.earthDeep, at: [0, -3.2, -0.75] },
      { shape: box(5.4, 1, 0.5), color: type === 'Oil' ? c.black : c.steel, at: [0, -4.35, -0.75] },
      { shape: box(5.4, 0.3, 0.5), color: c.rock, at: [0, -5, -0.75] },
    ]))
    const glass = new Mesh(tube(0.42, 0.42, -BOTTOM, 20).translate(0, BOTTOM / 2, 0), new MeshLambertMaterial({ color: c.glass, transparent: true, opacity: 0.3, side: DoubleSide, depthWrite: false }))
    scene.add(glass)
    const motor = part([
      { shape: tube(0.24, 0.24, 1.1, 8), color: c.orange },
      ...[-0.35, 0, 0.35].map((y) => ({ shape: box(0.56, 0.08, 0.14), color: c.steelLight, at: [0, y, 0] as [number, number, number] })),
    ])
    motor.position.y = -3.9
    motor.visible = lift === 'Esp'
    scene.add(motor)
    // An ESP gets power down a cable, and a gas-lift well gets gas from a compressor.
    if (lift === 'Esp') scene.add(part([
      { shape: box(1, 1.3, 0.8), color: c.petrol, at: [2.9, 0.65, 0.3] },
      { shape: tube(0.05, 0.05, 2.4, 6), color: c.black, at: [1.6, 0.12, 0.3], turn: [0, 0, Math.PI / 2] },
      { shape: tube(0.04, 0.04, 3.9, 6), color: c.black, at: [0.33, -1.9, 0.2] },
    ]))
    if (lift === 'GasLift') scene.add(part([
      { shape: box(1.9, 0.16, 1.2), color: c.steelDark, at: [2.9, 0.08, 0.3] },
      { shape: tube(0.4, 0.4, 1.6, 12), color: c.white, at: [2.9, 0.65, 0.3], turn: [0, 0, Math.PI / 2] },
      { shape: tube(0.07, 0.07, 2, 6), color: c.gold, at: [1.4, 0.5, 0.3], turn: [0, 0, Math.PI / 2] },
      ...[-1.4, -2.5, -3.6].map((y) => ({ shape: box(0.2, 0.28, 0.2), color: c.gold, at: [0.36, y, 0.2] as [number, number, number] })),
    ]))
    const drops = new InstancedMesh(solid([{ shape: lump(0.13, 1), color: type === 'Oil' ? c.orange : c.glass }]), new MeshLambertMaterial({ vertexColors: true }), DROPS)
    drops.frustumCulled = false
    scene.add(drops)

    let running = false
    let time = 0
    const matrix = new Matrix4()
    return {
      signs: { lift: new Vector3(0, -4.7, 0.6) },
      set(next) {
        running = next.running
      },
      update(seconds) {
        if (running) time += seconds
        motor.rotation.y = time * 9
        for (let i = 0; i < DROPS; i++) {
          const p = (i / DROPS + time * 0.16) % 1
          const size = lift === 'GasLift' ? 0.6 + 0.9 * p : 1
          drops.setMatrixAt(i, matrix.makeScale(size, size, size).setPosition(0.15 * Math.sin(i * 2.4), BOTTOM + 0.1 - (BOTTOM + 0.2) * p, 0.15 * Math.cos(i * 2.4)))
        }
        drops.instanceMatrix.needsUpdate = true
        return running
      },
    }
  })
