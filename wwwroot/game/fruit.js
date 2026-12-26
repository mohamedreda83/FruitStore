import { T, TAU, ball, box, clamp, col, lathe, merge, mesh, mix, move, noise, paint, rng, rod, sculpt, smooth, std, texture, tube } from './kit.js';

export const NAMES = ['مانجو', 'موز', 'برتقال', 'تفاح', 'فراولة', 'عنب', 'بطيخ', 'جوافة'];
const c1 = {}, C = h => c1[h] || (c1[h] = col(h));
const leaf = (len, wide, c) => paint(sculpt(new T.PlaneGeometry(wide, len, 4, 7), v => { const t = v.y / len + .5; v.x *= Math.sin(Math.PI * clamp(t, .03, 1)) ; v.z = -Math.abs(v.x) * .35 + Math.sin(t * 2.6) * len * .22; }).translate(0, len / 2, 0), c);
const stem = (r, h, c = '#6b4a2b') => paint(rod(r * .75, r, h, 7), c);

function mango() {
  const g = sculpt(ball(1, 28, 20), v => { const t = v.y; v.x *= .8 + .06 * t; v.z *= .72; v.y *= 1.12; v.x += .16 * (1 - t * t) - (t < -.6 ? (t + .6) * .3 : 0); });
  paint(g, (v, o) => {
    const n = noise(v.x * 3, v.y * 3, v.z * 3), f = noise(v.x * 26, v.y * 26, v.z * 26);
    o.copy(C('#f6a81c')).lerp(C('#d9441f'), smooth(-.1, .8, v.x * .7 + v.y * .55 + n * .5 - .25) * .9).lerp(C('#8fae35'), smooth(.1, .95, -v.x * .8 + v.y * .5 + n * .3 - .2) * .65);
    if (f > .8) o.lerp(C('#ffdf8a'), .3);
  });
  return merge([g, move(stem(.06, .22), -.02, 1.16, 0)]);
}
function banana() {
  const parts = [];
  for (let i = 0; i < 4; i++) {
    const g = tube([[0, .95, 0], [.1, .72, .02], [.36, .25, .03], [.42, -.35, .02], [.2, -.9, 0]], t => t < .12 ? mix(.055, .08, t / .12) : t > .93 ? mix(.17, .055, (t - .93) / .07) : mix(.12, .235, smooth(.1, .38, t)) - .06 * smooth(.7, .93, t), 26, 7);
    paint(g, (v, o) => { const n = noise(v.x * 9 + i * 7, v.y * 5, v.z * 9); o.copy(C('#f8cb2e')).lerp(C('#a5b43a'), smooth(.45, .95, v.y) * .75).lerp(C('#4a3118'), smooth(-.86, -.95, v.y)); if (n > .77) o.lerp(C('#8a5a1c'), .5); });
    parts.push(move(g, 0, 0, 0, 0, (i - 1.5) * .5, 0));
  }
  parts.push(move(paint(ball(.15, 10, 8), '#77602c'), 0, .98, 0, 0, 0, 0, [1, .8, 1]));
  return move(merge(parts), -.2, 0, 0);
}
function orange() {
  const g = sculpt(ball(1, 28, 20), v => { v.y *= .94; const r = Math.hypot(v.x, v.z); v.y -= Math.sign(v.y) * .07 * Math.exp(-r * r * 26); });
  paint(g, (v, o) => { const n = noise(v.x * 3, v.y * 3, v.z * 3); o.copy(C('#f58a13')).lerp(C('#fba92f'), n * .5).lerp(C('#a9a92c'), smooth(.86, 1, v.y) * .3); });
  return merge([g, move(paint(rod(.09, .11, .07, 6), '#5d7431'), 0, .87, 0), move(leaf(.75, .42, '#4d7a34'), .02, .88, 0, .9, .7, 0)]);
}
function apple() {
  const pts = [[0, -.72], [.16, -.78], [.36, -.86], [.62, -.72], [.86, -.36], [.99, .1], [.95, .5], [.74, .82], [.46, .92], [.22, .8], [.07, .62], [0, .58]];
  const curve = new T.CatmullRomCurve3(pts.map(p => new T.Vector3(p[0], p[1], 0)));
  const g = sculpt(lathe(curve.getPoints(24).map(p => [Math.max(0, p.x), p.y]), 28), v => { const a = Math.atan2(v.z, v.x), k = 1 + .028 * Math.cos(a * 5) * smooth(.2, -.8, v.y); v.x *= k; v.z *= k; });
  paint(g, (v, o) => { const a = Math.atan2(v.z, v.x), n = noise(a * 7 + 30, v.y * 1.4, 3), m = noise(v.x * 1.6 + 9, v.y * 1.6, v.z * 1.6); o.copy(C('#b8161c')).lerp(C('#e2502f'), n * .55).lerp(C('#e9b04a'), smooth(.5, .8, m) * .55 * smooth(-.9, .9, v.y + .5)).lerp(C('#a9a045'), smooth(.32, .05, Math.hypot(v.x, v.z)) * (v.y > 0 ? .9 : .4)); });
  return merge([g, move(stem(.045, .5), .04, .84, 0, 0, 0, -.18), move(leaf(.6, .34, '#5b8a3a'), .05, .88, 0, .3, .9, -.9)]);
}
function strawberry() {
  const curve = new T.CatmullRomCurve3([[0, -1.1], [.2, -1.02], [.52, -.55], [.8, .05], [.82, .42], [.55, .7], [.2, .74], [0, .7]].map(p => new T.Vector3(p[0], p[1], 0)));
  const pts = curve.getPoints(18), g = lathe(pts.map(p => [Math.max(0, p.x), p.y]), 20);
  paint(g, (v, o) => o.copy(C('#c30d1b')).lerp(C('#e2352c'), noise(v.x * 3, v.y * 3, v.z * 3) * .4).lerp(C('#f6b79a'), smooth(.6, .78, v.y) * .3));
  const parts = [g];
  for (let r = 0; r < 7; r++) {
    const t = .16 + r * .098, p = curve.getPoint(t), n = Math.max(4, Math.round(p.x * 13));
    for (let i = 0; i < n; i++) { const a = (i + r % 2 * .5) / n * TAU; parts.push(move(paint(new T.OctahedronGeometry(.034, 0), '#e8b04a'), Math.sin(a) * p.x * 1.005, p.y, Math.cos(a) * p.x * 1.005, 0, a, 0, [.7, 1.4, .5])); }
  }
  for (let i = 0; i < 8; i++) parts.push(move(leaf(.56, .3, i % 2 ? '#4f8b35' : '#3f7a2d'), 0, .73, 0, 1.55 + i % 2 * .15, i / 8 * TAU, 0, 1));
  parts.push(move(stem(.045, .3, '#5f9440'), 0, .88, 0, .2));
  return merge(parts.map(p => p.index ? p : withIndex(p)));
}
const withIndex = g => { g.setIndex([...Array(g.attributes.position.count).keys()]); return g; };
function grapes() {
  const parts = [], R = rng(77);
  const rows = [[7, .52, .5], [8, .62, .22], [7, .52, -.08], [6, .42, -.36], [4, .27, -.62], [2, .12, -.86], [1, 0, -1.08], [4, .22, .6]];
  for (const [n, r, y] of rows) for (let i = 0; i < n; i++) {
    const a = i / n * TAU + y * 5, d = r + (R() - .5) * .06, x = Math.sin(a) * d, z = Math.cos(a) * d * .85;
    const tone = R(), g = paint(ball(.235, 12, 9), (v, o) => o.copy(C('#4a1d4f')).lerp(C('#7b2f63'), tone * .7).lerp(C('#a48bb0'), smooth(-.1, .24, v.y) * .28));
    parts.push(move(g, x, y + (R() - .5) * .08, z));
  }
  parts.push(move(stem(.05, .55, '#7d7a3c'), 0, .92, 0, 0, 0, .15), move(leaf(.8, .8, '#5d8a38'), .05, .82, .1, .9, .5, 0));
  return merge(parts);
}
const melonSkin = () => texture(512, 256, (x, w, h) => {
  x.fillStyle = '#7fa850'; x.fillRect(0, 0, w, h);
  const R = rng(5);
  for (let i = 0; i < 1400; i++) { x.fillStyle = `rgba(${R() > .5 ? '205,222,150' : '70,110,50'},.16)`; x.fillRect(R() * w, R() * h, 2 + R() * 9, 1 + R() * 3); }
  for (let s = 0; s < 11; s++) for (let y = 0; y < h; y += 2) {
    const cx = (s + .5) * w / 11 + Math.sin(y * .09 + s * 2) * 4 + (noise(s * 9, y * .1, 1) - .5) * 14, k = 5 + noise(s * 5, y * .16, 4) * 13;
    x.fillStyle = '#1f4a26'; x.fillRect(cx - k / 2, y, k, 2);
    x.fillStyle = 'rgba(31,74,38,.35)'; x.fillRect(cx - k, y, k * 2, 2);
  }
});
const melonMeat = () => texture(256, 256, x => {
  const g = x.createRadialGradient(128, 128, 0, 128, 128, 128);
  g.addColorStop(0, '#ea4040'); g.addColorStop(.72, '#dc2c33'); g.addColorStop(.84, '#ee7a68'); g.addColorStop(.88, '#f4ead0'); g.addColorStop(.95, '#c9dc9a'); g.addColorStop(1, '#2c5a2c');
  x.fillStyle = g; x.fillRect(0, 0, 256, 256);
  const R = rng(9);
  for (let i = 0; i < 260; i++) { x.fillStyle = `rgba(255,${150 + R() * 80 | 0},130,.13)`; x.beginPath(); x.arc(R() * 256, R() * 256, 2 + R() * 9, 0, TAU); x.fill(); }
  for (let i = 0; i < 40; i++) { const a = i * 2.4, r = 26 + (i % 4) * 17 + R() * 7; x.save(); x.translate(128 + Math.cos(a) * r, 128 + Math.sin(a) * r); x.rotate(a); x.fillStyle = '#241511'; x.beginPath(); x.ellipse(0, 0, 5, 2.7, 0, 0, TAU); x.fill(); x.fillStyle = 'rgba(255,255,255,.5)'; x.fillRect(-1, -1.5, 2, 1); x.restore(); }
});
function guava() {
  const curve = new T.CatmullRomCurve3([[0, -.9], [.16, -.92], [.5, -.84], [.84, -.42], [.88, .02], [.68, .46], [.45, .82], [.24, .98], [0, 1]].map(p => new T.Vector3(p[0], p[1], 0)));
  const g = sculpt(lathe(curve.getPoints(22).map(p => [Math.max(0, p.x), p.y]), 26), v => { const n = 1 + (noise(v.x * 4, v.y * 4, v.z * 4) - .5) * .09; v.x *= n; v.z *= n; });
  paint(g, (v, o) => { const f = noise(v.x * 16, v.y * 16, v.z * 16); o.copy(C('#c6d45a')).lerp(C('#e6dc79'), noise(v.x * 2, v.y * 2, v.z * 2)).lerp(C('#7fa03f'), smooth(.2, 1, v.y) * .6); if (f > .76) o.lerp(C('#7d8a3c'), .35); });
  const parts = [g, move(stem(.05, .26, '#66733a'), 0, 1.08, 0), move(leaf(.85, .44, '#4c7a3a'), 0, 1, 0, .8, .4, 0)];
  for (let i = 0; i < 5; i++) parts.push(move(leaf(.2, .16, '#6d5b34'), Math.sin(i / 5 * TAU) * .1, -.9, Math.cos(i / 5 * TAU) * .1, 2.5, i / 5 * TAU, 0));
  return merge(parts);
}

const pores = texture(256, 256, (x, w) => { x.fillStyle = '#888'; x.fillRect(0, 0, w, w); const R = rng(3); for (let i = 0; i < 3800; i++) { const d = R() > .4; x.fillStyle = d ? 'rgba(30,30,30,.4)' : 'rgba(230,230,230,.25)'; x.beginPath(); x.arc(R() * w, R() * w, d ? 1.7 : 2.4, 0, TAU); x.fill(); } }, { repeat: [3, 2], data: true });

// geometry · half-width in a crate · how tall it stands · finish
export function makeFruits() {
  const look = (geo, size, more = {}) => ({ geo, size, mat: new T.MeshPhysicalMaterial({ vertexColors: true, roughness: .42, envMapIntensity: .9, side: T.DoubleSide, ...more }) });
  const melon = merge([paint(sculpt(ball(1, 32, 22), v => { v.y *= 1.12; }), '#fff'), move(stem(.05, .2, '#7a7440'), 0, 1.18, 0)]);
  const list = [
    look(mango(), .165, { roughness: .38, clearcoat: .25, clearcoatRoughness: .5 }),
    look(banana(), .235, { roughness: .5, clearcoat: .05 }),
    look(orange(), .148, { roughness: .46, bumpMap: pores, bumpScale: .8, clearcoat: .15, clearcoatRoughness: .45 }),
    look(apple(), .152, { roughness: .24, clearcoat: .7, clearcoatRoughness: .2 }),
    look(strawberry(), .112, { roughness: .3, clearcoat: .5, clearcoatRoughness: .25 }),
    look(grapes(), .23, { roughness: .28, clearcoat: .2, clearcoatRoughness: .5 }),
    look(melon, .3, { map: melonSkin(), roughness: .32, clearcoat: .4, clearcoatRoughness: .3 }),
    look(guava(), .145, { roughness: .5, bumpMap: pores, bumpScale: .3, clearcoat: .1, clearcoatRoughness: .5 }),
  ];
  const half = mesh(sculpt(new T.SphereGeometry(1, 32, 12, 0, TAU, Math.PI / 2, Math.PI / 2), v => { v.y *= 1.05; }), new T.MeshPhysicalMaterial({ vertexColors: false, map: list[6].mat.map, roughness: .35, clearcoat: .3 }));
  const face = mesh(new T.CircleGeometry(1, 40), new T.MeshPhysicalMaterial({ map: melonMeat(), roughness: .28, clearcoat: .5, clearcoatRoughness: .3 }), 2);
  face.rotation.x = -Math.PI / 2; half.add(face); half.scale.setScalar(.3);
  list[6].half = half;
  return list;
}

/** A crate's worth of fruit, darker towards the bottom like a real pile. */
export function pile(kind, fruit, seed) {
  const R = rng(seed + 3), spots = [], W = .84, D = .7, s = fruit.size, add = (x, y, z, dark, lie) => spots.push([x, y, z, dark, lie]);
  if (kind === 6) { add(-.2, .2, -.16, 1, 1); add(.24, .18, -.18, 1, 1); add(-.24, .17, .22, 1, 1); add(0, .52, -.14, 1, 1); }
  else if (kind === 1) { for (let r = 0; r < 3; r++) for (let i = 0; i < 4; i++) add(-.33 + i * .22, .16 + r * .1, .24 - r * .25, .75 + r * .1, 2); for (let i = 0; i < 3; i++) add(-.24 + i * .24, .38, .1 - i % 2 * .1, 1, 2); }
  else if (kind === 5) { for (let i = 0; i < 9; i++) add(-.29 + i % 3 * .29, .1 + (i / 3 | 0) * .05, .24 - (i / 3 | 0) * .24, .7, 3); for (let i = 0; i < 4; i++) add(-.17 + i % 2 * .34, .33, .15 - (i >> 1) * .26, 1, 3); add(0, .46, 0, 1, 3); }
  else {
    const step = s * (kind === 4 ? 1.55 : 1.8);
    for (let l = 0; l < 4; l++) {
      const w = W / 2 - s * .8 - l * step * .42, d = D / 2 - s * .7 - l * step * .42;
      if (w < 0 || d < 0) break;
      const nx = Math.max(1, Math.round(w * 2 / step) + 1), nz = Math.max(1, Math.round(d * 2 / step) + 1);
      for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) add((nx > 1 ? mix(-w, w, i / (nx - 1)) : 0) + (R() - .5) * s * .35, .06 + l * s * 1.22 + (R() - .5) * s * .25, (nz > 1 ? mix(-d, d, j / (nz - 1)) : 0) + (R() - .5) * s * .35, .5 + Math.min(.5, l * .22) + .08, 0);
    }
  }
  const m = new T.InstancedMesh(fruit.geo, fruit.mat, spots.length), o = new T.Object3D(), tint = new T.Color();
  m.castShadow = m.receiveShadow = true;
  spots.forEach(([x, y, z, dark, lie], i) => {
    o.position.set(x, y, z);
    if (lie === 1) o.rotation.set(1.3 + R() * .4, R() * TAU, R() * .8, 'YXZ');
    else if (lie === 2) o.rotation.set(-1.25 + R() * .15, (R() - .5) * .7, 1.35 + (R() - .5) * .25, 'YXZ');
    else if (lie === 3) o.rotation.set(-1.1 + R() * .5, R() * TAU, (R() - .5) * .6, 'YXZ');
    else o.rotation.set((R() - .5) * 2.2, R() * TAU, (R() - .5) * 2.2);
    o.scale.setScalar(s * (.92 + R() * .16));
    o.updateMatrix(); m.setMatrixAt(i, o.matrix); m.setColorAt(i, tint.setScalar(dark * (.93 + R() * .1)));
  });
  const g = new T.Group(); g.add(m);
  if (fruit.half) { const h = fruit.half.clone(); h.position.set(.2, .47, .2); h.rotation.set(.75, 0, -.12); g.add(h); }
  return g;
}
export { box };
