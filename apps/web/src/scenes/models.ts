import { type BufferGeometry, ConeGeometry, Group, Mesh, MeshBasicMaterial } from 'three'
import type { Palette } from './palette'
import { bar, box, lump, type Part, type Painted, part, plate, solid, type Triple, tube } from './solid'

const sides = [-1, 1] as const

/** A pumpjack, 7 long and 4.4 high, its well at x = -2.8. `pose` takes the crank angle in radians. */
export function pumpjack(c: Palette, accent = c.orange) {
  const model = new Group()
  model.add(part([
    { shape: box(6.6, 0.2, 1.5), color: c.steelDark, at: [0.4, 0.1, 0] },
    ...sides.flatMap((s): Part[] => [
      { shape: bar([-0.75, 0.2, s * 0.5], [0, 3.35, s * 0.16], 0.1), color: c.steel },
      { shape: bar([0.75, 0.2, s * 0.5], [0, 3.35, s * 0.16], 0.1), color: c.steel },
    ]),
    { shape: box(1, 1.1, 0.7), color: c.steel, at: [2.3, 0.75, 0] },
    { shape: box(0.7, 0.6, 0.6), color: c.steelLight, at: [3.3, 0.5, 0] },
    { shape: tube(0.2, 0.26, 0.7, 10), color: c.steelLight, at: [-2.8, 0.45, 0] },
    { shape: bar([-2.8, 0.55, 0], [-2.8, 0.55, 0.7], 0.08), color: c.steelLight },
  ]))
  const beam = part([
    { shape: box(4.7, 0.32, 0.36), color: c.steel, at: [-0.05, 0, 0] },
    { shape: plate([[-2.2, 0.28], [-2.55, 0.42], [-2.84, 0.1], [-2.9, -0.45], [-2.74, -1], [-2.45, -0.9], [-2.25, -0.2]], 0.46), color: accent },
    { shape: bar([0, 0, -0.45], [0, 0, 0.45], 0.16, 0.16, 10), color: c.steelLight },
    { shape: bar([2, 0, -0.55], [2, 0, 0.55], 0.1), color: c.steelLight },
  ])
  beam.position.y = 3.4
  const crank = part(sides.flatMap((s): Part[] => [
    { shape: box(1.1, 0.2, 0.12), color: c.steel, at: [-0.15, 0, s * 0.45] },
    { shape: plate([[0.05, -0.42], [0.62, -0.32], [0.8, 0], [0.62, 0.32], [0.05, 0.42]], 0.14), color: accent, at: [0, 0, s * 0.45] },
  ]))
  crank.position.set(2.3, 1.35, 0)
  const pitman = part(sides.map((s) => ({ shape: box(0.11, 1, 0.11), color: c.steelLight, at: [0, 0, s * 0.56] as Triple })))
  const rod = part([{ shape: tube(0.045, 0.045, 1.7, 6), color: c.white }])
  model.add(beam, crank, pitman, rod)

  // The crank turns, the beam rocks, and the polished rod follows the horsehead.
  const pose = (angle: number) => {
    const tilt = 0.27 * Math.sin(angle)
    beam.rotation.z = tilt
    crank.rotation.z = -angle
    const pin = [2.3 - 0.55 * Math.cos(angle), 1.35 + 0.55 * Math.sin(angle)] as const
    const tail = [2 * Math.cos(tilt), 3.4 + 2 * Math.sin(tilt)] as const
    pitman.position.set((pin[0] + tail[0]) / 2, (pin[1] + tail[1]) / 2, 0)
    pitman.rotation.z = Math.atan2(tail[1] - pin[1], tail[0] - pin[0]) - Math.PI / 2
    pitman.scale.y = Math.hypot(tail[0] - pin[0], tail[1] - pin[1])
    rod.position.set(-2.8, 1.55 - Math.sin(tilt) * 2.8, 0)
  }
  pose(0)
  return { model, pose }
}

/** The valves on top of a well that needs no pumpjack, 2.6 high. */
export const wellhead = (c: Palette, accent = c.orange): Painted =>
  part([
    { shape: box(1.6, 0.14, 1.6), color: c.steelLight, at: [0, 0.07, 0] },
    { shape: tube(0.34, 0.42, 0.5, 10), color: c.steel, at: [0, 0.39, 0] },
    { shape: tube(0.46, 0.46, 0.12, 10), color: c.steelDark, at: [0, 0.68, 0] },
    { shape: tube(0.2, 0.24, 1.5, 8), color: accent, at: [0, 1.45, 0] },
    { shape: tube(0.3, 0.3, 0.1, 10), color: c.steelDark, at: [0, 2.2, 0] },
    { shape: bar([-0.85, 1.6, 0], [0.85, 1.6, 0], 0.13, 0.13, 8), color: accent },
    { shape: bar([0.85, 1.6, 0], [0.85, 0.1, 0], 0.09), color: c.steelLight },
    ...sides.map((s) => ({ shape: tube(0.26, 0.26, 0.05, 10), color: c.error, at: [s * 0.5, 1.6, 0.24] as Triple, turn: [Math.PI / 2, 0, 0] as Triple })),
    { shape: tube(0.26, 0.26, 0.05, 10), color: c.error, at: [0, 1.1, 0.3], turn: [Math.PI / 2, 0, 0] },
    { shape: tube(0.13, 0.13, 0.3, 8), color: c.steelLight, at: [0, 2.4, 0] },
  ])

export const tankParts = (c: Palette, radius: number, height: number, x = 0, z = 0): Part[] => [
  { shape: tube(radius, radius, height, 20), color: c.white, at: [x, height / 2, z] },
  { shape: tube(0.12, radius + 0.05, 0.26, 20), color: c.steelLight, at: [x, height + 0.13, z] },
  { shape: tube(radius + 0.03, radius + 0.03, 0.18, 20), color: c.orange, at: [x, height * 0.78, z] },
  ...sides.map((s) => ({ shape: box(0.05, height, 0.05), color: c.steel, at: [x + radius * 0.8 + s * 0.12, height / 2, z + radius * 0.68] as Triple })),
  ...Array.from({ length: Math.floor(height / 0.3) }, (_, i) => ({ shape: box(0.26, 0.04, 0.04), color: c.steel, at: [x + radius * 0.8, 0.2 + i * 0.3, z + radius * 0.68] as Triple })),
]

/** A flare stack. `burn` moves the flame: 0 is out, 1 is normal. */
export function flare(c: Palette, height = 4.6) {
  const model = new Group()
  model.add(part([
    { shape: tube(0.09, 0.13, height, 8), color: c.steel, at: [0, height / 2, 0] },
    { shape: tube(0.19, 0.12, 0.3, 8), color: c.steelDark, at: [0, height, 0] },
    { shape: box(0.8, 0.16, 0.8), color: c.steelLight, at: [0, 0.08, 0] },
    ...[0, 1, 2].map((i) => ({ shape: bar([0, height * 0.75, 0], [1.1 * Math.cos(i * 2.09), 0, 1.1 * Math.sin(i * 2.09)], 0.015), color: c.steelLight })),
  ]))
  const cone = (radius: number, size: number, color: string) => new Mesh(new ConeGeometry(radius, size, 7).translate(0, size / 2, 0), new MeshBasicMaterial({ color }))
  const flame = new Group()
  flame.add(cone(0.34, 1.35, '#ff7a1f'), cone(0.21, 0.85, '#ffd56b'))
  // The inner flame is wider at its foot, or the outer one would hide it.
  flame.children[1]!.scale.set(1.7, 1, 1.7)
  flame.position.y = height + 0.1
  model.add(flame)
  const burn = (time: number, size = 1) => {
    flame.visible = size > 0.02
    flame.scale.set(size * (1 + 0.1 * Math.sin(time * 13)), size * (1 + 0.16 * Math.sin(time * 17) + 0.1 * Math.sin(time * 29)), size * (1 + 0.1 * Math.cos(time * 11)))
    flame.rotation.set(0.06 * Math.sin(time * 5), time * 0.8, -0.14 - 0.08 * Math.sin(time * 3.1))
  }
  burn(0)
  return { model, burn }
}

const wheels = (c: Palette, radius: number, width: number, twin = false) =>
  part(sides.flatMap((s): Part[] => [
    { shape: tube(radius, radius, twin ? 0.3 : 0.18, 12), color: c.black, at: [0, 0, s * width], turn: [Math.PI / 2, 0, 0] },
    { shape: tube(radius * 0.5, radius * 0.5, twin ? 0.33 : 0.21, 5), color: c.steelLight, at: [0, 0, s * width], turn: [Math.PI / 2, 0, 0] },
  ]))

/** Puts a body on axles. The vehicle drives towards +x, and `roll` takes the distance driven. */
function vehicle(c: Palette, body: Part[], axles: number[], radius: number, width: number, twin = false) {
  const model = new Group()
  const all = axles.map((x) => {
    const axle = wheels(c, radius, width, twin)
    axle.position.set(x, radius, 0)
    return axle
  })
  model.add(part(body), ...all)
  return { model, roll: (distance: number) => all.forEach((axle) => (axle.rotation.z = -distance / radius)) }
}

/** An oil tanker, 6 long. */
export const tanker = (c: Palette) =>
  vehicle(c, [
    { shape: box(5.6, 0.16, 0.8), color: c.black, at: [0, 0.66, 0] },
    { shape: tube(0.72, 0.72, 3.5, 14), color: c.steelLight, at: [-1.05, 1.42, 0], turn: [0, 0, Math.PI / 2] },
    { shape: tube(0.745, 0.745, 0.3, 14), color: c.orange, at: [-1.05, 1.42, 0], turn: [0, 0, Math.PI / 2] },
    ...[-2.1, -1.05, 0].map((x) => ({ shape: tube(0.2, 0.2, 0.16, 8), color: c.steel, at: [x, 2.18, 0] as Triple })),
    { shape: plate([[1.05, 0.6], [1.05, 2.3], [2, 2.3], [2.4, 1.5], [2.85, 1.4], [2.85, 0.6]], 1.4), color: c.orange },
    { shape: plate([[1.95, 1.5], [1.95, 2.2], [2.08, 2.2], [2.43, 1.52]], 1.24), color: c.glass },
    { shape: plate([[1.4, 1.55], [1.4, 2.15], [1.95, 2.15], [2.15, 1.55]], 1.44), color: c.glass },
    { shape: tube(0.06, 0.06, 1.2, 6), color: c.steelDark, at: [0.95, 2.1, 0.5] },
    ...sides.map((s) => ({ shape: box(0.05, 0.16, 0.26), color: c.sun, at: [2.86, 0.95, s * 0.48] as Triple })),
  ], [-2.3, -1.5, 0.3, 2.15], 0.42, 0.62, true)

/** The crew's ute, 3.4 long. */
export const ute = (c: Palette) =>
  vehicle(c, [
    { shape: box(3.3, 0.42, 1.36), color: c.white, at: [0, 0.68, 0] },
    { shape: plate([[-0.35, 0.85], [-0.25, 1.5], [0.6, 1.5], [1, 0.85]], 1.24), color: c.white },
    { shape: plate([[-0.25, 0.92], [-0.18, 1.42], [0.55, 1.42], [0.86, 0.92]], 1.28), color: c.steel },
    { shape: plate([[0.66, 0.92], [0.6, 1.4], [0.68, 1.4], [1.02, 0.88]], 1.1), color: c.glass },
    { shape: box(1.2, 0.05, 1.1), color: c.black, at: [-0.98, 0.9, 0] },
    { shape: box(3.32, 0.1, 1.38), color: c.orange, at: [0, 0.64, 0] },
    { shape: box(0.7, 0.32, 0.45), color: c.error, at: [-0.95, 1.06, 0.15] },
    { shape: tube(0.09, 0.09, 0.14, 8), color: c.orange, at: [0.15, 1.57, 0] },
    ...sides.map((s) => ({ shape: box(0.04, 0.14, 0.24), color: c.sun, at: [1.66, 0.74, s * 0.48] as Triple })),
  ], [-1, 1.05], 0.34, 0.6)

/** Somebody in a hard hat, 1.75 high, who looks towards +z. */
export const personParts = (c: Palette, vest = c.orange, hat = c.white): Part[] => [
  ...sides.flatMap((s): Part[] => [
    { shape: box(0.17, 0.7, 0.2), color: c.petrol, at: [s * 0.12, 0.39, 0] },
    { shape: box(0.18, 0.1, 0.3), color: c.black, at: [s * 0.12, 0.05, 0.04] },
    { shape: bar([s * 0.27, 1.28, 0], [s * 0.35, 0.78, 0.1], 0.07), color: vest },
    { shape: lump(0.075), color: c.skin, at: [s * 0.355, 0.74, 0.11] },
  ]),
  { shape: tube(0.25, 0.22, 0.62, 8), color: vest, at: [0, 1.04, 0], size: [1, 1, 0.72] },
  { shape: tube(0.255, 0.25, 0.07, 8), color: c.white, at: [0, 1.02, 0], size: [1, 1, 0.74] },
  { shape: lump(0.17, 1), color: c.skin, at: [0, 1.52, 0] },
  { shape: tube(0.1, 0.2, 0.14, 10), color: hat, at: [0, 1.66, 0] },
  { shape: tube(0.24, 0.24, 0.03, 10), color: hat, at: [0, 1.59, 0.03] },
]

/** A red kangaroo, 2 high, that looks towards +x. */
export const kangaroo = (c: Palette): Painted =>
  part([
    { shape: lump(0.5, 1), color: c.roo, at: [-0.05, 0.88, 0], size: [0.82, 1, 0.66], turn: [0, 0, -0.45] },
    { shape: lump(0.33, 1), color: c.roo, at: [0.26, 1.32, 0], size: [0.85, 1.1, 0.75], turn: [0, 0, -0.4] },
    { shape: lump(0.3, 1), color: c.rooLight, at: [0.2, 0.98, 0], size: [0.85, 1.25, 0.8], turn: [0, 0, -0.4] },
    { shape: bar([0.34, 1.45, 0], [0.54, 1.82, 0], 0.15, 0.1), color: c.roo },
    { shape: lump(0.17, 1), color: c.roo, at: [0.62, 1.88, 0], size: [1.15, 0.95, 0.85] },
    { shape: bar([0.66, 1.86, 0], [0.92, 1.78, 0], 0.11, 0.06), color: c.rooLight },
    { shape: lump(0.045), color: c.black, at: [0.93, 1.79, 0] },
    { shape: bar([-0.3, 0.72, 0], [-0.85, 0.22, 0], 0.17, 0.1), color: c.roo },
    { shape: bar([-0.85, 0.22, 0], [-1.5, 0.08, 0], 0.1, 0.03), color: c.roo },
    ...sides.flatMap((s): Part[] => [
      { shape: bar([0.55, 1.98, s * 0.07], [0.45, 2.3, s * 0.15], 0.07, 0.02, 5), color: c.roo },
      { shape: lump(0.028), color: c.black, at: [0.73, 1.93, s * 0.12] },
      { shape: lump(0.28, 1), color: c.roo, at: [-0.02, 0.62, s * 0.24], size: [1.15, 0.95, 0.55] },
      { shape: bar([0.18, 0.5, s * 0.27], [-0.2, 0.12, s * 0.27], 0.09, 0.06), color: c.roo },
      { shape: box(0.62, 0.08, 0.15), color: c.roo, at: [0.08, 0.05, s * 0.27] },
      { shape: bar([0.4, 1.25, s * 0.2], [0.62, 0.98, s * 0.17], 0.06, 0.04), color: c.roo },
    ]),
  ])

/** How high and how tilted a hopping kangaroo is. One hop is `beat` from 0 to 1, and the feet touch the ground at both ends. */
export function hop(animal: Mesh, beat: number, height: number) {
  const p = beat % 1
  animal.position.y = height * 4 * p * (1 - p)
  animal.rotation.z = 0.28 * Math.cos(p * Math.PI)
}

/** A warning triangle on a post, 1.6 high, looking towards +z. The mark says the same as its colour. */
export const warningParts = (c: Palette, color = c.error): Part[] => [
  { shape: tube(0.05, 0.05, 0.85, 6), color: c.steelLight, at: [0, 0.42, 0] },
  { shape: plate([[-0.5, 0], [0.5, 0], [0, 0.86]], 0.07), color, at: [0, 0.75, 0] },
  { shape: plate([[-0.34, 0], [0.34, 0], [0, 0.59]], 0.09), color: c.white, at: [0, 0.84, 0] },
  { shape: box(0.09, 0.24, 0.12), color: c.black, at: [0, 1.13, 0] },
  { shape: lump(0.055), color: c.black, at: [0, 0.94, 0.02] },
]

/** A boom gate across z. `open` turns the arm from 0, closed, to 1. */
export function boomGate(c: Palette, reach = 2.8) {
  const model = new Group()
  model.add(part([
    { shape: box(0.34, 1, 0.34), color: c.petrol, at: [0, 0.5, -reach / 2 - 0.2] },
    { shape: box(0.12, 0.74, 0.12), color: c.steelLight, at: [0, 0.37, reach / 2 + 0.1] },
  ]))
  const arm = part(Array.from({ length: 6 }, (_, i) => ({ shape: box(0.09, 0.14, reach / 6), color: i % 2 ? c.white : c.error, at: [0, 0, ((i + 0.5) * reach) / 6] as Triple })))
  arm.position.set(0, 0.84, -reach / 2)
  model.add(arm)
  return { model, open: (share: number) => (arm.rotation.x = -share * 1.35) }
}

/** An open workshop, 4.4 wide, with its mouth towards +z. */
export const shed = (c: Palette): Painted =>
  part([
    { shape: box(4.4, 0.1, 3), color: c.steelLight, at: [0, 0.05, 0] },
    { shape: box(4.4, 2.2, 0.1), color: c.white, at: [0, 1.2, -1.45] },
    ...sides.map((s) => ({ shape: box(0.1, 2.2, 3), color: c.white, at: [s * 2.15, 1.2, 0] as Triple })),
    { shape: plate([[-2.4, 2.25], [2.4, 2.25], [0, 3.1]], 3.2), color: c.petrol },
    { shape: box(4.4, 0.3, 0.12), color: c.orange, at: [0, 2.15, 1.5] },
    { shape: box(1.5, 0.7, 0.6), color: c.wood, at: [-1, 0.45, -1] },
    { shape: box(0.5, 1.4, 0.5), color: c.error, at: [1.5, 0.8, -1.1] },
  ])

export const crateParts = (c: Palette, at: Triple = [0, 0, 0]): Part[] => [
  { shape: box(0.62, 0.5, 0.62), color: c.wood, at: [at[0], at[1] + 0.25, at[2]] },
  { shape: box(0.65, 0.09, 0.65), color: c.orange, at: [at[0], at[1] + 0.25, at[2]] },
]

/** Two gum trees and a clump of spinifex, standing on y = 0. */
export const plants = (c: Palette): BufferGeometry[] => [
  solid([
    { shape: bar([0, 0, 0], [0.2, 1.7, 0], 0.14, 0.09), color: c.trunk },
    { shape: bar([0.2, 1.7, 0], [-0.5, 2.6, 0.1], 0.08, 0.04), color: c.trunk },
    { shape: bar([0.2, 1.7, 0], [0.85, 2.7, -0.1], 0.08, 0.04), color: c.trunk },
    { shape: lump(0.8), color: c.leaf, at: [-0.55, 2.9, 0.1], size: [1.15, 0.55, 1] },
    { shape: lump(0.85), color: c.leafDeep, at: [0.8, 3.05, -0.1], size: [1.1, 0.6, 1] },
    { shape: lump(0.55), color: c.leafLight, at: [0.2, 3.4, 0.2], size: [1.2, 0.6, 1] },
  ]),
  solid([
    { shape: bar([0, 0, 0], [-0.12, 1.1, 0], 0.11, 0.07), color: c.trunk },
    { shape: lump(0.62), color: c.leafDeep, at: [-0.12, 1.5, 0], size: [1.1, 0.75, 1] },
    { shape: lump(0.42), color: c.leafLight, at: [0.22, 1.85, 0.1], size: [1.1, 0.7, 1] },
  ]),
  solid(Array.from({ length: 9 }, (_, i) => ({ shape: bar([0, 0, 0], [0.42 * Math.cos(i * 2.4), 0.5 + 0.12 * (i % 3), 0.42 * Math.sin(i * 2.4)], 0.07, 0.01, 4), color: i % 2 ? c.spinifex : c.leafLight }))),
]
