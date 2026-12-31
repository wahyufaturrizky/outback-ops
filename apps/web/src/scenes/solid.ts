import {
  BoxGeometry, BufferGeometry, type Color, CylinderGeometry, Euler, ExtrudeGeometry, Float32BufferAttribute, IcosahedronGeometry,
  Matrix4, Mesh, MeshLambertMaterial, Quaternion, Shape, Vector3,
} from 'three'

export type Triple = [x: number, y: number, z: number]
export interface Part {
  shape: BufferGeometry
  color: Color
  at?: Triple
  turn?: Triple
  size?: Triple
}

/** Joins coloured parts into one geometry, so a whole model costs one draw call. */
export function solid(parts: Part[]): BufferGeometry {
  const positions: number[] = []
  const colors: number[] = []
  const point = new Vector3()
  for (const { shape, color, at = [0, 0, 0], turn = [0, 0, 0], size = [1, 1, 1] } of parts) {
    const matrix = new Matrix4().compose(new Vector3(...at), new Quaternion().setFromEuler(new Euler(...turn)), new Vector3(...size))
    const corners = shape.getAttribute('position')
    const order = shape.index
    for (let i = 0; i < (order ?? corners).count; i++) {
      point.fromBufferAttribute(corners, order ? order.getX(i) : i).applyMatrix4(matrix)
      positions.push(point.x, point.y, point.z)
      colors.push(color.r, color.g, color.b)
    }
    shape.dispose()
  }
  const geometry = new BufferGeometry()
  geometry.setAttribute('position', new Float32BufferAttribute(positions, 3))
  geometry.setAttribute('color', new Float32BufferAttribute(colors, 3))
  // No shared corners, so every face is flat. That is the low-poly look.
  geometry.computeVertexNormals()
  return geometry
}

export const paint = () => new MeshLambertMaterial({ vertexColors: true })

export type Painted = Mesh<BufferGeometry, MeshLambertMaterial>
export function part(parts: Part[], shadow = true): Painted {
  const mesh = new Mesh(solid(parts), paint())
  mesh.castShadow = mesh.receiveShadow = shadow
  return mesh
}

export const box = (w: number, h: number, d: number) => new BoxGeometry(w, h, d)
export const tube = (top: number, bottom: number, height: number, sides = 8) => new CylinderGeometry(top, bottom, height, sides)
export const lump = (radius: number, detail = 0) => new IcosahedronGeometry(radius, detail)

/** A round bar from one point to another. */
export function bar(from: Triple, to: Triple, start: number, end = start, sides = 6): BufferGeometry {
  const a = new Vector3(...from)
  const way = new Vector3(...to).sub(a)
  const length = way.length()
  return new CylinderGeometry(end, start, length, sides)
    .translate(0, length / 2, 0)
    .applyQuaternion(new Quaternion().setFromUnitVectors(new Vector3(0, 1, 0), way.normalize()))
    .translate(a.x, a.y, a.z)
}

/** A side view in x and y, made `depth` thick and centred on z. */
export function plate(points: [number, number][], depth: number): BufferGeometry {
  const shape = new Shape()
  points.forEach(([x, y], i) => (i ? shape.lineTo(x, y) : shape.moveTo(x, y)))
  return new ExtrudeGeometry(shape, { depth, bevelEnabled: false }).translate(0, 0, -depth / 2)
}

/** Repeatable "random" numbers, so the land is the same on every visit. */
export function dice(seed: number) {
  let s = seed
  return () => {
    s = (s * 16807) % 2147483647
    return s / 2147483647
  }
}
