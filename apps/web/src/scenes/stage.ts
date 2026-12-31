import { type Camera, InstancedMesh, Mesh, type Scene, WebGLRenderer } from 'three'

export interface Stage {
  /** Starts drawing again after `update` let the scene rest. */
  wake(): void
  dispose(): void
}

interface StageOptions {
  host: HTMLElement
  scene: Scene
  camera: Camera
  shadows?: boolean
  resize(width: number, height: number): void
  /**
   * Moves the scene on. `still` means the person prefers reduced motion: jump to the end of every movement.
   * Return false when nothing is moving, so an idle page uses no GPU.
   */
  update(seconds: number, still: boolean): boolean
}

/** Frames slower than this, on average, make the picture a little less sharp instead of jerky. */
const SLOW_FRAME = 1 / 40

/**
 * Runs one Three.js scene. It pauses off screen, draws single frames for people who prefer reduced motion, and
 * returns null without WebGL. Every scene is decoration, so the page must make sense without it.
 */
export function startStage({ host, scene, camera, shadows = false, resize, update }: StageOptions): Stage | null {
  let renderer: WebGLRenderer
  try {
    renderer = new WebGLRenderer({ antialias: true, alpha: true })
  } catch {
    return null
  }
  let ratio = Math.min(devicePixelRatio, 2)
  renderer.setPixelRatio(ratio)
  renderer.shadowMap.enabled = shadows
  host.appendChild(renderer.domElement)

  const reduced = matchMedia('(prefers-reduced-motion: reduce)')
  let frame = 0
  let last = 0
  let visible = true
  let count = 0
  let spent = 0

  /** Every 40 frames, asks whether this device keeps up. */
  let before = 0
  const sharpness = (seconds: number) => {
    spent += seconds
    if (++count < 40) return
    const average = spent / count
    count = spent = 0
    if (before && average > before * 0.9) {
      // Less sharp did not help, so something else sets the pace, such as a browser that saves power. Undo it for good.
      ratio = Math.min(devicePixelRatio, 2)
      renderer.setPixelRatio(ratio)
      before = Infinity
    } else if (before !== Infinity && average > SLOW_FRAME && ratio > 1) {
      before = average
      ratio = Math.max(1, ratio - 0.5)
      renderer.setPixelRatio(ratio)
    } else if (before !== Infinity) before = 0
  }

  const draw = (now: number) => {
    frame = 0
    const seconds = Math.min(Math.max(now - last, 1) / 1000, 0.1)
    last = now
    const moving = update(seconds, reduced.matches)
    renderer.render(scene, camera)
    if (!moving || !visible || reduced.matches) return
    sharpness(seconds)
    frame = requestAnimationFrame(draw)
  }
  const wake = () => {
    if (frame || !visible) return
    // One frame ago. With no time passed, nothing would move and the scene would rest again at once.
    last = performance.now() - 17
    frame = requestAnimationFrame(draw)
  }

  const sizes = new ResizeObserver(() => {
    const { clientWidth: width, clientHeight: height } = host
    if (!width || !height) return
    renderer.setSize(width, height)
    resize(width, height)
    wake()
  })
  sizes.observe(host)
  const visibility = new IntersectionObserver((entries) => {
    visible = entries[entries.length - 1]!.isIntersecting
    wake()
  })
  visibility.observe(host)
  reduced.addEventListener('change', wake)

  return {
    wake,
    dispose() {
      cancelAnimationFrame(frame)
      sizes.disconnect()
      visibility.disconnect()
      reduced.removeEventListener('change', wake)
      scene.traverse((item) => {
        if ('shadow' in item) (item as unknown as { dispose(): void }).dispose()
        if (!(item instanceof Mesh)) return
        item.geometry.dispose()
        for (const material of [item.material].flat()) material.dispose()
        if (item instanceof InstancedMesh) item.dispose()
      })
      renderer.dispose()
      renderer.forceContextLoss()
      renderer.domElement.remove()
    },
  }
}

/** Moves a value towards its target at the same speed on every screen. */
export function approach(value: number, target: number, speed: number, seconds: number): number {
  const next = target + (value - target) * Math.exp(-speed * seconds)
  return Math.abs(next - target) < 0.001 ? target : next
}
