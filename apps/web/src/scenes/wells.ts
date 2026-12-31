import { type BufferGeometry, Group, Mesh, MeshLambertMaterial, Vector3 } from 'three'
import { island, startScene, type StartScene, target } from './kit'
import { pumpjack, warningParts, wellhead } from './models'
import { part, tube } from './solid'
import { PLOT, wellPlots, type WellSpot } from './state'

/** Every well as a small model on the plot of its field. Rod pumps nod at their live strokes per minute. */
export const start: StartScene<WellSpot[]> = (options) => {
  const layout = (narrow: boolean) => wellPlots(options.state, narrow)
  return startScene(options, (narrow) => ({ look: [0, 0, 0.4], far: narrow ? 30 : 26, width: layout(narrow).width * 1.1, yaw: 0, pitch: narrow ? 0.85 : 0.6 }), (kit) => {
    const { c, scene } = kit
    const { plots, spots } = layout(kit.narrow)
    for (const { x, z } of plots) island(kit, PLOT.width, PLOT.depth, x, z)
    const colours = { Producing: c.success, Alarm: c.error, Maintenance: c.warning, ShutIn: c.grey }
    const models = new Map(options.state.map((w, i) => {
      const { x, z } = spots.get(w.id)!
      const group = new Group()
      group.position.set(x, 0, z)
      const pad = new Mesh(tube(1.18, 1.18, 0.08, 28), new MeshLambertMaterial())
      pad.position.y = 0.04
      pad.receiveShadow = true
      const post = part(warningParts(c))
      post.position.set(0.95, 0.05, 0.75)
      post.scale.setScalar(0.8)
      const jack = w.pumpjack ? pumpjack(c) : null
      const top = jack?.model ?? wellhead(c)
      top.scale.setScalar(jack ? 0.32 : 0.62)
      top.position.y = 0.08
      group.add(pad, post, top, target(w.id, [2.4, 1.8, 2.1], [0, 0.9, 0]))
      scene.add(group)
      return [w.id, { group, pad, post, jack, spm: 0, angle: i * 1.3 }] as [string, { group: Group; pad: Mesh<BufferGeometry, MeshLambertMaterial>; post: Mesh; jack: ReturnType<typeof pumpjack> | null; spm: number; angle: number }]
    }))
    return {
      signs: Object.fromEntries(plots.map(({ field, x, z }) => [field, new Vector3(x, 1.5, z - PLOT.depth / 2)])),
      set(next) {
        for (const w of next) {
          const model = models.get(w.id)
          if (!model) continue
          model.group.visible = w.shown
          model.pad.material.color.copy(colours[w.status])
          model.post.visible = w.status === 'Alarm'
          model.spm = w.spm
        }
      },
      update(seconds) {
        let moving = false
        for (const m of models.values()) {
          if (!m.jack || !m.group.visible) continue
          m.angle += (seconds * m.spm * Math.PI) / 30
          m.jack.pose(m.angle)
          moving ||= m.spm > 0
        }
        return moving
      },
    }
  })
}
