import {
  BufferGeometry, CatmullRomCurve3, CircleGeometry, DirectionalLight, DoubleSide, Float32BufferAttribute, Fog, HemisphereLight, InstancedMesh, Matrix4, Mesh,
  MeshBasicMaterial, PerspectiveCamera, PlaneGeometry, Points, PointsMaterial, Quaternion, Scene, Vector3,
} from 'three'
import { flare, hop, kangaroo, plants, pumpjack, tanker, tankParts } from './models'
import { palette } from './palette'
import { bar, box, dice, lump, paint, part, solid, type Triple } from './solid'
import { approach, startStage } from './stage'

export interface LoginScene {
  /** 1 at rest, higher while somebody types or signs in. */
  pace(value: number): void
  dispose(): void
}

const HAZE = '#d9804f'
const TANKS = { x: 7.2, z: -4.2 }
const ROAD = new CatmullRomCurve3([[-34, 0.5], [-16, 3.4], [-4, 4.1], [6, 1.4], [16, 0.2], [40, -4]].map(([x, z]) => new Vector3(x, 0.03, z)))
/** Where the tanker stops, as a share of the road: beside the tanks. */
const STOP = 0.555
const TRIP = { arrive: 8, load: 4, leave: 7, rest: 2 }

/** The tanker's place on the road at a time: it slows down for the tanks, loads, and drives on. */
export function tankerAt(time: number) {
  const t = time % (TRIP.arrive + TRIP.load + TRIP.leave + TRIP.rest)
  if (t < TRIP.arrive) return { at: STOP * (1 - (1 - t / TRIP.arrive) ** 2), loading: false }
  if (t < TRIP.arrive + TRIP.load) return { at: STOP, loading: true }
  return { at: Math.min(1, STOP + (1 - STOP) * ((t - TRIP.arrive - TRIP.load) / TRIP.leave) ** 2), loading: false }
}

/**
 * The sign-in page: an outback lease at sunset. A pumpjack nods, a tanker loads at the tanks, the flare flickers,
 * galahs cross the sky, and a kangaroo hops past with her joey. The sky is the page's own background.
 */
export function startLogin(host: HTMLElement): LoginScene | null {
  const c = palette(false)
  const small = matchMedia('(max-width: 1023px)').matches
  const scene = new Scene()
  scene.fog = new Fog(HAZE, 34, 100)
  scene.add(new HemisphereLight('#ffc9a0', '#7a3a24', 1.7))
  const sun = new DirectionalLight('#ffb978', 3)
  sun.position.set(16, 11, 9)
  sun.castShadow = !small
  sun.shadow.mapSize.set(2048, 2048)
  Object.assign(sun.shadow.camera, { left: -17, right: 17, top: 15, bottom: -12, near: 1, far: 60 })
  sun.shadow.normalBias = 0.05
  scene.add(sun)

  const flat = (shape: BufferGeometry, color: string, opacity = 1) => new Mesh(shape, new MeshBasicMaterial({ color, fog: false, transparent: opacity < 1, opacity, depthWrite: opacity === 1 }))
  const disc = flat(new CircleGeometry(5, 40), '#ffd891')
  const glow = Array.from({ length: 16 }, (_, i) => flat(new CircleGeometry(5.4 + i * 0.75, 48), '#ffb468', 0.03))
  for (const [i, mesh] of [disc, ...glow].entries()) {
    mesh.position.set(33, 1.5, -92 + i * 0.05)
    scene.add(mesh)
  }

  // Red ground that rolls a little far away, and flat-topped ranges behind it.
  const land = new PlaneGeometry(220, 130, 44, 26).rotateX(-Math.PI / 2).translate(0, 0, -40)
  const spots = land.getAttribute('position')
  for (let i = 0; i < spots.count; i++) {
    const [x, z] = [spots.getX(i), spots.getZ(i)]
    const wild = Math.min(1, Math.max(0, (Math.hypot(x * 0.6, z) - 15) / 20))
    spots.setY(i, wild * 0.8 * (Math.sin(x * 0.31) * Math.cos(z * 0.27)) - 0.01)
  }
  const ground = part([{ shape: land, color: c.earth }])
  ground.castShadow = false
  scene.add(ground)
  const ranges = [[-40, -62, 13, 3.6], [-16, -70, 17, 2.6], [8, -74, 9, 3.8], [47, -66, 11, 3], [64, -72, 15, 4.4], [-66, -70, 18, 4.6]] as const
  scene.add(part(ranges.flatMap(([x, z, r, h]) => [
    { shape: lump(1, 1), color: c.rock, at: [x, 0, z] as Triple, size: [r * 1.25, h * 0.6, r * 0.6] as Triple },
    { shape: bar([x, 0, z], [x, h, z], r * 0.72, r * 0.6, 9), color: c.earthDeep, at: [0, 0, z * 0.5] as Triple, size: [1, 1, 0.5] as Triple },
  ]), false))

  // The road is drawn along the line that the tanker drives.
  const edge: number[] = []
  const points = ROAD.getSpacedPoints(100)
  const sideways = points.map((_, i) => {
    const t = ROAD.getTangentAt(i / 100)
    return new Vector3(-t.z, 0, t.x).multiplyScalar(1.25)
  })
  for (let i = 0; i < 100; i++) {
    const [a, b, s, t] = [points[i]!, points[i + 1]!, sideways[i]!, sideways[i + 1]!]
    const corner = (p: Vector3, way: Vector3, sign: number) => [p.x + way.x * sign, 0.03, p.z + way.z * sign]
    edge.push(...corner(a, s, 1), ...corner(b, t, 1), ...corner(b, t, -1), ...corner(a, s, 1), ...corner(b, t, -1), ...corner(a, s, -1))
  }
  const track = new BufferGeometry().setAttribute('position', new Float32BufferAttribute(edge, 3))
  const road = part([{ shape: track, color: c.road }])
  road.material.side = DoubleSide
  road.castShadow = false
  scene.add(road)

  const jack = pumpjack(c)
  jack.model.position.set(-3.4, 0, -1.4)
  jack.model.scale.setScalar(1.2)
  jack.model.rotation.y = 0.12
  const hose = part([{ shape: bar([TANKS.x - 0.2, 0.7, TANKS.z + 1.3], [TANKS.x - 1, 0.5, TANKS.z + 3.4], 0.09), color: c.black }, { shape: bar([TANKS.x - 1, 0.5, TANKS.z + 3.4], [TANKS.x - 1, 1.1, TANKS.z + 4.6], 0.09), color: c.black }])
  scene.add(jack.model, hose, part([
    ...tankParts(c, 1.45, 3.1, TANKS.x - 1.7, TANKS.z),
    ...tankParts(c, 1.45, 3.1, TANKS.x + 1.7, TANKS.z),
    { shape: box(7.4, 0.12, 3.8), color: c.earthDeep, at: [TANKS.x, 0.04, TANKS.z] },
    { shape: bar([-6.2, 0.25, -1.2], [TANKS.x - 3, 0.25, TANKS.z], 0.08), color: c.steelLight },
  ]))
  const stack = flare(c, 6)
  stack.model.position.set(12, 0, -8)
  scene.add(stack.model)

  // Gum trees behind, and spinifex in front.
  const roll = dice(23)
  const kinds = plants(c).map((shape, kind) => {
    const wanted = [small ? 14 : 26, small ? 16 : 34, small ? 60 : 130][kind]!
    const mesh = new InstancedMesh(shape, paint(), wanted)
    for (let n = 0; n < wanted;) {
      const [x, z, size, turn] = [(roll() - 0.5) * 84, kind === 2 ? 13 - 44 * roll() : -9 - 36 * roll(), 0.8 + roll() * 0.7, roll() * 6.283]
      const onRoad = points.some((p) => Math.hypot(p.x - x, p.z - z) < 2)
      const taken = (Math.abs(x + 3) < 6.4 && Math.abs(z + 1.4) < 2.4) || (Math.abs(x - 8.4) < 6 && Math.abs(z + 6) < 4.4) || (Math.abs(z - 7.6) < 1.3 && kind === 2)
      if (onRoad || taken) continue
      mesh.setMatrixAt(n++, new Matrix4().compose(new Vector3(x, 0, z), new Quaternion().setFromAxisAngle(new Vector3(0, 1, 0), turn), new Vector3(size, size, size)))
    }
    mesh.castShadow = !small
    return mesh
  })
  scene.add(...kinds)

  const truck = tanker(c)
  scene.add(truck.model)
  const DUST = 14
  const dust = new InstancedMesh(lump(0.34, 1), new MeshBasicMaterial({ color: '#e9b58c', transparent: true, opacity: 0.35, depthWrite: false }), DUST)
  dust.frustumCulled = false
  scene.add(dust)

  const mother = kangaroo(c)
  const joey = kangaroo(c)
  mother.scale.setScalar(1.15)
  joey.scale.setScalar(0.62)
  mother.rotation.y = joey.rotation.y = Math.PI
  mother.rotation.order = joey.rotation.order = 'YXZ'
  scene.add(mother, joey)

  const wing = (s: number): Triple => [0, 0.06, s * 0.27]
  const birds = new InstancedMesh(solid([
    { shape: lump(0.16, 1), color: c.error.clone().lerp(c.white, 0.55), size: [1.7, 0.8, 0.8] },
    ...[-1, 1].map((s) => ({ shape: box(0.2, 0.03, 0.5), color: c.grey, at: wing(s), turn: [s * -0.35, 0, 0] as Triple })),
  ]), new MeshBasicMaterial({ vertexColors: true, fog: false }), 7)
  birds.frustumCulled = false
  scene.add(birds)

  const sky: number[] = []
  for (let i = 0; i < 160; i++) sky.push((roll() - 0.5) * 190, 24 + roll() * 60, -95)
  const stars = new Points(new BufferGeometry().setAttribute('position', new Float32BufferAttribute(sky, 3)), new PointsMaterial({ color: '#ffffff', size: 1.8, sizeAttenuation: false, transparent: true, opacity: 0.7, fog: false }))
  scene.add(stars)

  const camera = new PerspectiveCamera(34, 1, 1, 220)
  const look = new Vector3(0.6, 2.4, 0)
  let far = 26
  let time = 3
  let speed = 1
  let goal = 1
  const pointer = { x: 0, y: 0, nowX: 0, nowY: 0 }
  const [matrix, still] = [new Matrix4(), new Quaternion()]

  /** Hops from right to left. Halfway the pair rests, looks around, and carries on. */
  function mob() {
    const t = (time * 0.92) % 24
    const hops = t < 7 ? t * 1.9 : t < 11 ? 13.3 : 13.3 + (t - 11) * 1.9
    const beat = t >= 7 && t < 11 ? 0 : hops
    const x = 19 - hops * 1.35
    mother.position.set(x, 0, 7.4)
    hop(mother, beat, 1.05)
    joey.position.set(x + 2.6, 0, 8.1)
    hop(joey, beat ? beat * 1.5 + 0.3 : 0, 0.65)
    if (!beat) mother.rotation.z = joey.rotation.z = 0
    mother.rotation.y = Math.PI + (beat ? 0 : 0.8 * Math.sin(((t - 7) / 4) * Math.PI))
  }

  function arrange() {
    jack.pose(time * 1.15)
    stack.burn(time)
    mob()
    const { at, loading } = tankerAt(time)
    const spot = ROAD.getPointAt(at)
    const way = ROAD.getTangentAt(at)
    truck.model.position.copy(spot)
    truck.model.rotation.y = Math.atan2(-way.z, way.x)
    truck.roll(at * ROAD.getLength())
    hose.visible = loading
    const moving = !loading && at > 0.02 && at < 0.98
    for (let i = 0; i < DUST; i++) {
      const p = (i / DUST + time * 0.8) % 1
      const s = moving ? 0.4 + 1.5 * p : 0
      dust.setMatrixAt(i, matrix.makeScale(s * (1 - p * 0.4), s * (1 - p * 0.4), s * (1 - p * 0.4)).setPosition(spot.x - way.x * (2.6 + p * 3.4), 0.25 + p * 0.9, spot.z - way.z * (2.6 + p * 3.4) + 0.5 * Math.sin(i * 4)))
    }
    dust.instanceMatrix.needsUpdate = true
    for (let i = 0; i < birds.count; i++) {
      const x = ((time * 2.1 + i * 1.5) % 66) - 33
      birds.setMatrixAt(i, matrix.compose(new Vector3(x, 9.4 + 0.5 * Math.sin(i * 2 + time * 0.7), -9 + (i % 2 ? i : -i) * 0.8), still, new Vector3(1.4, 1.4 * (0.4 + Math.sin(time * 9 + i)), 1.4)))
    }
    birds.instanceMatrix.needsUpdate = true
    stars.material.opacity = 0.6 + 0.2 * Math.sin(time * 1.3)
  }

  const stage = startStage({
    host,
    scene,
    camera,
    shadows: !small,
    resize(width, height) {
      camera.aspect = width / height
      // The pumpjack and the tanks must fit from left to right. The words cover the top, so the land moves down.
      far = Math.max(24, 9.6 / (Math.tan((camera.fov * Math.PI) / 360) * camera.aspect))
      camera.setViewOffset(width, height, 0, -height * (width < 640 ? 0.2 : 0.25), width, height)
    },
    update(seconds, calm) {
      if (calm) time = 9.2
      else {
        speed = approach(speed, goal, 3, seconds)
        time += seconds * speed
      }
      pointer.nowX = calm ? 0 : approach(pointer.nowX, pointer.x, 3, seconds)
      pointer.nowY = calm ? 0 : approach(pointer.nowY, pointer.y, 3, seconds)
      arrange()
      const yaw = -0.16 + pointer.nowX * 0.14 + (calm ? 0 : 0.05 * Math.sin(time * 0.13))
      const pitch = 0.17 + pointer.nowY * 0.04
      camera.position.set(Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), Math.cos(yaw) * Math.cos(pitch)).multiplyScalar(far).add(look)
      camera.lookAt(look)
      return true
    },
  })
  if (!stage) return null
  const follow = (event: PointerEvent) => {
    if (event.pointerType !== 'mouse') return
    pointer.x = (event.clientX / innerWidth) * 2 - 1
    pointer.y = (event.clientY / innerHeight) * 2 - 1
  }
  addEventListener('pointermove', follow, { passive: true })
  return {
    pace(value) {
      goal = value
    },
    dispose() {
      removeEventListener('pointermove', follow)
      stars.geometry.dispose()
      stars.material.dispose()
      stage.dispose()
    },
  }
}
