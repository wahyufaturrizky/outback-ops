import { Box3, DirectionalLight, Group, HemisphereLight, Mesh, type Object3D, PerspectiveCamera, Scene, Vector3, WebGLRenderer } from 'three'
import { boomGate, crateParts, flare, personParts, pumpjack, shed, tankParts, warningParts } from './models'
import { palette } from './palette'
import { lump, part, type Triple } from './solid'

const SIZE = 112

/** Draws one small 3D picture for every menu, once, and lets go of WebGL again. Returns nothing without WebGL. */
export function drawMenuIcons(): Record<string, string> {
  let renderer: WebGLRenderer
  try {
    renderer = new WebGLRenderer({ antialias: true, alpha: true })
  } catch {
    return {}
  }
  const c = palette(false)
  // The sidebar is dark, so dark steel would disappear on it.
  c.steel.set('#8fa6b2')
  c.steelDark.set('#6c828e')
  c.petrol.set('#4f9dbb')
  const several = (...items: Object3D[]) => new Group().add(...items)
  const gate = boomGate(c, 2.4)
  gate.open(0.45)
  gate.model.rotation.y = Math.PI / 2
  const guard = part(personParts(c))
  guard.position.set(0.5, 0, -0.7)
  const stack = flare(c, 2.3)
  const smoke = part([0, 1, 2].map((i) => ({ shape: lump(0.42 - i * 0.08, 1), color: c.white, at: [0.75 + i * 0.42, 3.1 + i * 0.42, 0] as Triple })))
  const crates = part([...crateParts(c, [-0.9, 0, 1.9]), ...crateParts(c, [-0.1, 0, 1.9]), ...crateParts(c, [-0.5, 0.5, 1.9])])
  crates.scale.setScalar(1.3)
  const second = part(personParts(c, c.petrol, c.gold))
  second.position.set(-0.75, 0, -0.35)
  const models: Record<string, Object3D> = {
    '/': part([...tankParts(c, 1, 2, -1.1), ...tankParts(c, 1, 2.7, 1.1)]),
    '/wells': pumpjack(c).model,
    '/work-orders': several(shed(c), crates),
    '/permits': several(gate.model, guard),
    '/hse': part(warningParts(c, c.warning)),
    '/emissions': several(stack.model, smoke),
    '/admin': several(part(personParts(c)), second),
  }

  renderer.setSize(SIZE, SIZE)
  const camera = new PerspectiveCamera(24, 1, 0.1, 100)
  const pictures: Record<string, string> = {}
  for (const [to, model] of Object.entries(models)) {
    const scene = new Scene()
    const sun = new DirectionalLight('#fff0d6', 2.8)
    sun.position.set(-3, 6, 6)
    scene.add(new HemisphereLight('#ffffff', '#c98a62', 2.2), sun, model)
    model.rotation.y += to === '/permits' ? 0 : -0.45
    const frame = new Box3().setFromObject(model)
    const middle = frame.getCenter(new Vector3())
    const size = frame.getSize(new Vector3())
    const reach = Math.max(size.x, size.y) / 2 / Math.tan((12 * Math.PI) / 180) + size.z / 2
    camera.position.copy(middle).add(new Vector3(0, 0.28, 1).normalize().multiplyScalar(reach * 1.04))
    camera.lookAt(middle)
    renderer.render(scene, camera)
    pictures[to] = renderer.domElement.toDataURL()
    model.traverse((o) => {
      if (!(o instanceof Mesh)) return
      o.geometry.dispose()
      o.material.dispose()
    })
  }
  renderer.dispose()
  renderer.forceContextLoss()
  return pictures
}
