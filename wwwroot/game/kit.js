// Small modelling helpers: everything in the game is built here in code, so there are no model files to load.
import * as T from './three.module.min.js';
export { T };
export const TAU = Math.PI * 2;
export const clamp = (v, a = 0, b = 1) => Math.max(a, Math.min(b, v));
export const mix = (a, b, t) => a + (b - a) * t;
export const smooth = (a, b, v) => { const t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); };
export const col = h => new T.Color(h);
export function rng(seed) { let s = seed; return () => { s = (s * 16807 + 11) % 2147483647; return s / 2147483647; }; }

const hash = (x, y, z) => { const n = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return n - Math.floor(n); };
export function noise(x, y, z) {
  const X = Math.floor(x), Y = Math.floor(y), Z = Math.floor(z), f = t => t * t * (3 - 2 * t), u = f(x - X), v = f(y - Y), w = f(z - Z);
  const l = (dy, dz) => mix(hash(X, Y + dy, Z + dz), hash(X + 1, Y + dy, Z + dz), u);
  return mix(mix(l(0, 0), l(1, 0), v), mix(l(0, 1), l(1, 1), v), w);
}

/** Moves every point of a shape, then recomputes how it catches light. */
export function sculpt(geo, fn) {
  const p = geo.attributes.position, v = new T.Vector3();
  for (let i = 0; i < p.count; i++) { v.fromBufferAttribute(p, i); fn(v); p.setXYZ(i, v.x, v.y, v.z); }
  weld(geo);
  return geo;
}
// Normals that ignore the texture seam, or a dark line shows on every sphere.
function weld(geo) {
  geo.computeVertexNormals();
  const p = geo.attributes.position, n = geo.attributes.normal, sum = new Map();
  const key = i => `${Math.round(p.getX(i) * 5000)},${Math.round(p.getY(i) * 5000)},${Math.round(p.getZ(i) * 5000)}`;
  for (let i = 0; i < p.count; i++) { const k = key(i), s = sum.get(k) || [0, 0, 0]; s[0] += n.getX(i); s[1] += n.getY(i); s[2] += n.getZ(i); sum.set(k, s); }
  for (let i = 0; i < p.count; i++) { const s = sum.get(key(i)), l = Math.hypot(...s) || 1; n.setXYZ(i, s[0] / l, s[1] / l, s[2] / l); }
}
export function paint(geo, c) {
  const p = geo.attributes.position, a = new Float32Array(p.count * 3), v = new T.Vector3(), fixed = typeof c === 'function' ? null : col(c), out = new T.Color();
  for (let i = 0; i < p.count; i++) { if (fixed) out.copy(fixed); else { v.fromBufferAttribute(p, i); c(v, out); } a.set([out.r, out.g, out.b], i * 3); }
  geo.setAttribute('color', new T.BufferAttribute(a, 3));
  return geo;
}
export const move = (geo, x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0, s = 1) =>
  geo.applyMatrix4(new T.Matrix4().compose(new T.Vector3(x, y, z), new T.Quaternion().setFromEuler(new T.Euler(rx, ry, rz)), Array.isArray(s) ? new T.Vector3(...s) : new T.Vector3(s, s, s)));

/** One shape out of many painted ones: one draw call instead of twenty. */
export function merge(list) {
  let n = 0, m = 0;
  for (const g of list) { n += g.attributes.position.count; m += g.index ? g.index.count : g.attributes.position.count; }
  const pos = new Float32Array(n * 3), nor = new Float32Array(n * 3), color = new Float32Array(n * 3).fill(1), uv = new Float32Array(n * 2), idx = new Uint32Array(m);
  let o = 0, q = 0;
  for (const g of list) {
    pos.set(g.attributes.position.array, o * 3); nor.set(g.attributes.normal.array, o * 3); uv.set(g.attributes.uv.array, o * 2);
    if (g.attributes.color) color.set(g.attributes.color.array, o * 3);
    const c = g.attributes.position.count;
    if (g.index) for (let i = 0; i < g.index.count; i++) idx[q++] = g.index.array[i] + o; else for (let i = 0; i < c; i++) idx[q++] = i + o;
    o += c; g.dispose();
  }
  const out = new T.BufferGeometry();
  out.setAttribute('position', new T.BufferAttribute(pos, 3)); out.setAttribute('normal', new T.BufferAttribute(nor, 3));
  out.setAttribute('color', new T.BufferAttribute(color, 3)); out.setAttribute('uv', new T.BufferAttribute(uv, 2)); out.setIndex(new T.BufferAttribute(idx, 1));
  return out;
}
export const ball = (r, w = 20, h = 14) => new T.SphereGeometry(r, w, h);
export const box = (x, y, z) => new T.BoxGeometry(x, y, z);
export const rod = (a, b, h, n = 12) => new T.CylinderGeometry(a, b, h, n);
export const pill = (r, l, n = 12) => new T.CapsuleGeometry(r, l, 6, n);
export const lathe = (pts, n = 32) => new T.LatheGeometry(pts.map(p => new T.Vector2(p[0], p[1])), n);
/** A tube along points whose thickness changes on the way. */
export function tube(points, radius, seg = 16, around = 10) {
  const curve = new T.CatmullRomCurve3(points.map(p => new T.Vector3(...p))), g = new T.TubeGeometry(curve, seg, 1, around);
  const p = g.attributes.position, c = new T.Vector3(), v = new T.Vector3();
  for (let i = 0; i <= seg; i++) {
    curve.getPointAt(i / seg, c); const r = radius(i / seg);
    for (let j = 0; j <= around; j++) { const k = i * (around + 1) + j; v.fromBufferAttribute(p, k).sub(c).normalize().multiplyScalar(r).add(c); p.setXYZ(k, v.x, v.y, v.z); }
  }
  weld(g);
  return g;
}
export function canvas(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h); return c; }
export function texture(w, h, draw, { repeat, data } = {}) {
  const t = new T.CanvasTexture(canvas(w, h, draw));
  if (!data) t.colorSpace = T.SRGBColorSpace;
  if (repeat) { t.wrapS = t.wrapT = T.RepeatWrapping; t.repeat.set(...repeat); }
  t.anisotropy = 4;
  return t;
}
export const std = o => new T.MeshStandardMaterial({ roughness: .7, ...o });
export function mesh(geo, mat, shadow = 3) { const m = new T.Mesh(geo, mat); m.castShadow = !!(shadow & 1); m.receiveShadow = !!(shadow & 2); return m; }
