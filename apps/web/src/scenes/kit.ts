import {
  BoxGeometry, DirectionalLight, ExtrudeGeometry, Group, HemisphereLight, InstancedMesh, Matrix4, Mesh, MeshBasicMaterial, PerspectiveCamera,
  Quaternion, Raycaster, Scene, Shape, Vector2, Vector3,
} from 'three'
import { plants } from './models'
import { type Palette, palette } from './palette'
import { dice, paint, part, type Triple } from './solid'
import { approach, type Stage, startStage } from './stage'

export interface SceneOptions<S> {
  host: HTMLElement
  /** Holds one element per sign, marked with `data-sign`. */
  signs: HTMLElement
  state: S
  dark: boolean
  onPick?: (id: string) => void
}
export interface SceneHandle<S> {
  set(state: S): void
  dispose(): void
}
/** Every scene module exports one of these as `start`. It returns null without WebGL. */
export type StartScene<S> = (options: SceneOptions<S>) => SceneHandle<S> | null

export interface Content<S> {
  /** `first` is true for the state that the scene opens with: show it at once, without a movement. */
  set(state: S, first: boolean): void
  /** Return false when nothing moves. */
  update(seconds: number, still: boolean): boolean
  /** What a narrow screen looks at, from left to right. */
  centre?(): number
  /** Where the signs stand. */
  signs: Record<string, Vector3>
}
interface View {
  look: Triple
  far: number
  /** This much of the scene must fit from left to right, also on a phone. */
  width: number
  /** On a narrow screen a long scene shows only this much, around `centre` of the content. */
  close?: number
  yaw: number
  pitch: number
}
export interface Kit {
  c: Palette
  scene: Scene
  /** Small screens get no shadows. */
  small: boolean
  /** The panel is as narrow as on a phone. */
  narrow: boolean
}

/** What all scenes inside the app share: light, camera, signs, clicking and turning. */
export function startScene<S>({ host, signs, state, dark, onPick }: SceneOptions<S>, choose: View | ((narrow: boolean) => View), build: (kit: Kit) => Content<S>): SceneHandle<S> | null {
  const c = palette(dark)
  const small = matchMedia('(max-width: 1023px)').matches
  const narrow = host.clientWidth < 640
  const view = typeof choose === 'function' ? choose(narrow) : choose
  const scene = new Scene()
  scene.add(new HemisphereLight(dark ? '#a9c4e6' : '#ffffff', dark ? '#5a3a30' : '#c98a62', dark ? 2.7 : 2))
  const sun = new DirectionalLight(c.sun, dark ? 2.6 : 2.4)
  sun.position.set(-12, 22, 14)
  sun.castShadow = !small
  sun.shadow.mapSize.set(2048, 2048)
  const reach = view.width * 0.6
  Object.assign(sun.shadow.camera, { left: -reach, right: reach, top: reach, bottom: -reach, near: 1, far: 70 })
  sun.shadow.normalBias = 0.04
  scene.add(sun)
  const content = build({ c, scene, small, narrow })
  content.set(state, true)

  const camera = new PerspectiveCamera(28, 1, 0.5, 200)
  const look = new Vector3(...view.look)
  let far = view.far
  let yaw = view.yaw
  let yawGoal = view.yaw
  let size = { width: 1, height: 1 }

  const spot = new Vector3()
  function aim() {
    look.x = view.close !== undefined && size.width < 640 && content.centre ? content.centre() : view.look[0]
    camera.position.set(Math.sin(yaw) * Math.cos(view.pitch), Math.sin(view.pitch), Math.cos(yaw) * Math.cos(view.pitch)).multiplyScalar(far).add(look)
    camera.lookAt(look)
    camera.updateMatrixWorld()
    const placed: { x: number; y: number; half: number }[] = []
    for (const sign of signs.querySelectorAll<HTMLElement>('[data-sign]')) {
      const at = content.signs[sign.dataset.sign!]
      if (at) spot.copy(at).project(camera)
      const isSeen = at !== undefined && Math.abs(spot.x) < 1
      sign.style.visibility = isSeen ? 'visible' : 'hidden'
      if (!isSeen) continue
      // Never cut off at the edge.
      const half = sign.offsetWidth / 2 + 4
      const x = Math.min(size.width - half, Math.max(half, ((spot.x + 1) / 2) * size.width))
      const height = sign.offsetHeight
      let y = Math.max(height + 4, ((1 - spot.y) / 2) * size.height)
      // A sign that would cover an earlier one moves below it.
      for (const other of placed.sort((a, b) => a.y - b.y))
        if (Math.abs(other.x - x) < other.half + half - 4 && Math.abs(other.y - y) < height + 2) y = other.y + height + 2
      placed.push({ x, y, half })
      sign.style.transform = `translate(-50%, -100%) translate(${x}px, ${y}px)`
    }
  }

  const stage: Stage | null = startStage({
    host,
    scene,
    camera,
    shadows: !small,
    resize(width, height) {
      size = { width, height }
      camera.aspect = width / height
      camera.updateProjectionMatrix()
      const across = width < 640 ? (view.close ?? view.width) : view.width
      far = Math.max(view.far, across / 2 / (Math.tan((camera.fov * Math.PI) / 360) * camera.aspect))
    },
    update(seconds, still) {
      yaw = still ? yawGoal : approach(yaw, yawGoal, 9, seconds)
      const moving = content.update(seconds, still)
      aim()
      return moving || yaw !== yawGoal
    },
  })
  if (!stage) return null

  // Clicking and turning are extras. The page offers the same in normal links, buttons and rows.
  const ray = new Raycaster()
  const under = (event: PointerEvent) => {
    const frame = host.getBoundingClientRect()
    ray.setFromCamera(new Vector2(((event.clientX - frame.left) / frame.width) * 2 - 1, 1 - ((event.clientY - frame.top) / frame.height) * 2), camera)
    return ray.intersectObjects(scene.children, true).find((hit) => hit.object.userData.pick && hit.object.parent?.visible)?.object.userData.pick as string | undefined
  }
  let grip: { x: number; yaw: number; moved: boolean } | null = null
  const down = (event: PointerEvent) => {
    grip = { x: event.clientX, yaw: yawGoal, moved: false }
  }
  const move = (event: PointerEvent) => {
    if (!grip) {
      if (event.pointerType === 'mouse') host.style.cursor = onPick && under(event) ? 'pointer' : 'grab'
      return
    }
    const way = event.clientX - grip.x
    if (Math.abs(way) < 6 && !grip.moved) return
    grip.moved = true
    yawGoal = grip.yaw - way * 0.01
    stage.wake()
  }
  const up = (event: PointerEvent) => {
    const id = grip && !grip.moved && onPick ? under(event) : undefined
    grip = null
    if (id) onPick!(id)
  }
  const cancel = () => {
    grip = null
  }
  const listeners = { pointerdown: down, pointermove: move, pointerup: up, pointercancel: cancel, pointerleave: cancel }
  for (const [name, act] of Object.entries(listeners)) host.addEventListener(name, act as EventListener)

  return {
    set(next) {
      content.set(next, false)
      stage.wake()
    },
    dispose() {
      for (const [name, act] of Object.entries(listeners)) host.removeEventListener(name, act as EventListener)
      stage.dispose()
    },
  }
}

/** A piece of red land with rounded corners, its top at y = 0. */
export function island({ c, scene }: Kit, width: number, depth: number, x = 0, z = 0) {
  const [w, d, r] = [width / 2, depth / 2, 1.1]
  const shape = new Shape()
  shape.moveTo(-w + r, -d).lineTo(w - r, -d).quadraticCurveTo(w, -d, w, -d + r).lineTo(w, d - r).quadraticCurveTo(w, d, w - r, d).lineTo(-w + r, d).quadraticCurveTo(-w, d, -w, d - r).lineTo(-w, -d + r).quadraticCurveTo(-w, -d, -w + r, -d)
  const layer = (top: number, height: number) => new ExtrudeGeometry(shape, { depth: height, bevelEnabled: false, curveSegments: 8 }).rotateX(-Math.PI / 2).translate(x, top - height, z)
  const land = part([{ shape: layer(0, 0.22), color: c.earth }, { shape: layer(-0.22, 0.4), color: c.rock }, { shape: layer(-0.62, 0.45), color: c.earthDeep }])
  land.castShadow = false
  scene.add(land)
}

/** Gum trees and spinifex at random places of a rectangle, except where `free` says no. */
export function bush({ c, scene, small }: Kit, area: { x: number; z: number; count: number; size?: number; seed?: number }, free: (x: number, z: number) => boolean) {
  const roll = dice(area.seed ?? 5)
  const spots: Matrix4[][] = [[], [], []]
  for (let i = 0, found = 0; i < 4000 && found < area.count; i++) {
    const [x, z, kind, turn, size] = [(roll() - 0.5) * area.x, (roll() - 0.5) * area.z, roll(), roll() * 6.283, (area.size ?? 0.5) * (0.8 + roll() * 0.5)]
    if (!free(x, z)) continue
    spots[kind < 0.22 ? 0 : kind < 0.45 ? 1 : 2]!.push(new Matrix4().compose(new Vector3(x, 0, z), new Quaternion().setFromAxisAngle(new Vector3(0, 1, 0), turn), new Vector3(size, size, size)))
    found++
  }
  plants(c).forEach((geometry, i) => {
    const mesh = new InstancedMesh(geometry, paint(), spots[i]!.length)
    spots[i]!.forEach((at, n) => mesh.setMatrixAt(n, at))
    mesh.castShadow = !small
    scene.add(mesh)
  })
}

/** An invisible box that can be clicked. */
export function target(id: string, size: Triple, at: Triple) {
  const mesh = new Mesh(new BoxGeometry(...size), new MeshBasicMaterial({ visible: false }))
  mesh.position.set(...at)
  mesh.userData.pick = id
  return mesh
}

/** Puts models in a group at a place, at one scale. */
export function place(items: (Group | Mesh)[], at: Triple, scale = 1, turn = 0) {
  const group = new Group()
  group.add(...items)
  group.position.set(...at)
  group.scale.setScalar(scale)
  group.rotation.y = turn
  return group
}
