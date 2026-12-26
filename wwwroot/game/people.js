import { T, TAU, ball, box, canvas, clamp, col, lathe, merge, mesh, mix, move, noise, paint, pill, rng, rod, sculpt, smooth, std, texture, tube } from './kit.js';

const LOOKS = [
  { skin: '#c98f66', top: 'plaid', c: ['#7d2f2a', '#e9dccb', '#33405e'], hair: 'short', hc: '#241a15', stache: 1 },
  { skin: '#e0ae88', top: 'dress', c: ['#2f6a6b', '#e8d9b8'], hijab: '#d9c3a0', lash: 1 },
  { skin: '#b97f56', top: 'galabeya', c: ['#e9e4d8', '#c9c0ad'], cap: 'taqiyah', beard: '#e9e6e0', hair: 'short', hc: '#d8d4cc', old: 1 },
  { skin: '#d49c72', top: 'hoodie', c: ['#39567f', '#e8e8e8'], hair: 'curly', hc: '#1d1512' },
  { skin: '#e6b792', top: 'dress', c: ['#8c3f52', '#f3d9d0'], hijab: '#33456b', lash: 1, glasses: 1 },
  { skin: '#a56f49', top: 'work', c: ['#d9822b', '#2e4a66'], cap: 'cap', beard: '#1e1612', hair: 'short', hc: '#1e1612' },
  { skin: '#edc3a0', top: 'dress', c: ['#e3a63a', '#7b3a24'], hair: 'long', hc: '#4a2817', lash: 1 },
  { skin: '#c38b63', top: 'suit', c: ['#3c4250', '#f2f2f0', '#a23330'], hair: 'side', hc: '#6d6964', stache: 1, glasses: 1, old: 1 },
  // the shop's own people: you, the helper and the delivery rider
  { skin: '#c68c62', top: 'apron', c: ['#e9e2d2', '#b4481c', '#8a9aa6'], hair: 'side', hc: '#221813', stache: 1 },
  { skin: '#b67c54', top: 'apron', c: ['#4d6070', '#b4481c', '#5d7182'], hair: 'curly', hc: '#1a1310' },
  { skin: '#a8714b', top: 'hoodie', c: ['#a83a20', '#f0d9b0'], cap: 'cap', hair: 'short', hc: '#1c1511' },
];

function cloth(look) {
  const { top, c } = look;
  return texture(1024, 512, (x, w, h) => {
    x.fillStyle = c[0]; x.fillRect(0, 0, w, h);
    const R = rng(c[0].length * 97 + top.length * 13), mid = w / 2;
    if (top === 'plaid') {
      for (let i = 0; i < 16; i++) { const p = i * w / 16; x.fillStyle = c[1] + '55'; x.fillRect(p, 0, 9, h); x.fillStyle = c[2] + '88'; x.fillRect(p + 26, 0, 20, h); }
      for (let i = 0; i < 9; i++) { const p = i * h / 9; x.fillStyle = c[1] + '55'; x.fillRect(0, p, w, 8); x.fillStyle = c[2] + '88'; x.fillRect(0, p + 23, w, 18); }
      x.fillStyle = 'rgba(0,0,0,.25)'; x.fillRect(mid - 14, 0, 3, h); for (let i = 0; i < 7; i++) { x.fillStyle = '#f3ead9'; x.beginPath(); x.arc(mid, h - 60 - i * 62, 6, 0, TAU); x.fill(); }
    } else if (top === 'galabeya') {
      for (let i = 0; i < 90; i++) { x.fillStyle = c[1] + '99'; x.fillRect(i * w / 90, 0, 3, h); }
      x.strokeStyle = '#b79f6d'; x.lineWidth = 7; x.strokeRect(mid - 22, -10, 44, 210); for (let i = 0; i < 4; i++) { x.fillStyle = '#8f7a4e'; x.beginPath(); x.arc(mid, 28 + i * 44, 6, 0, TAU); x.fill(); }
    } else if (top === 'dress') {
      for (let i = 0; i < 130; i++) { const a = R() * w, b = R() * h, s = 5 + R() * 6; x.fillStyle = c[1]; for (let k = 0; k < 5; k++) { x.beginPath(); x.arc(a + Math.cos(k * TAU / 5) * s, b + Math.sin(k * TAU / 5) * s, s * .62, 0, TAU); x.fill(); } x.fillStyle = c[0]; x.beginPath(); x.arc(a, b, s * .45, 0, TAU); x.fill(); }
    } else if (top === 'hoodie') {
      x.strokeStyle = 'rgba(0,0,0,.3)'; x.lineWidth = 5; x.beginPath(); x.moveTo(mid - 130, h); x.lineTo(mid - 95, h - 190); x.lineTo(mid + 95, h - 190); x.lineTo(mid + 130, h); x.stroke();
      x.strokeStyle = c[1]; x.lineWidth = 6; for (const s of [-1, 1]) { x.beginPath(); x.moveTo(mid + s * 34, 0); x.quadraticCurveTo(mid + s * 44, 70, mid + s * 36, 150); x.stroke(); }
    } else if (top === 'apron') {
      for (let i = 0; i < 60; i++) { x.fillStyle = c[2] + '66'; x.fillRect(i * w / 60, 0, 5, h); }
      x.fillStyle = c[1]; x.fillRect(mid - 175, 210, 350, h); x.fillRect(mid - 105, 95, 210, 130); x.fillRect(mid - 105, 0, 22, 110); x.fillRect(mid + 83, 0, 22, 110);
      x.strokeStyle = 'rgba(255,240,220,.4)'; x.lineWidth = 3; x.strokeRect(mid - 80, 290, 160, 95); x.fillStyle = 'rgba(0,0,0,.18)'; x.fillRect(mid - 175, 210, 350, 5);
    } else if (top === 'work') {
      x.fillStyle = c[1]; x.fillRect(mid - 150, 190, 300, h); x.fillRect(mid - 150, 0, 42, h); x.fillRect(mid + 108, 0, 42, h);
      x.strokeStyle = 'rgba(255,255,255,.35)'; x.setLineDash([9, 6]); x.lineWidth = 3; x.strokeRect(mid - 70, 250, 140, 110); x.setLineDash([]);
      x.fillStyle = '#e8c65a'; for (const s of [-129, 129]) { x.beginPath(); x.arc(mid + s, 208, 11, 0, TAU); x.fill(); }
    } else {
      x.fillStyle = c[1]; x.beginPath(); x.moveTo(mid - 74, 0); x.lineTo(mid, 330); x.lineTo(mid + 74, 0); x.fill();
      x.fillStyle = c[2]; x.beginPath(); x.moveTo(mid - 14, 0); x.lineTo(mid + 14, 0); x.lineTo(mid + 20, 240); x.lineTo(mid, 285); x.lineTo(mid - 20, 240); x.fill();
      x.fillStyle = 'rgba(255,255,255,.07)'; for (const s of [-1, 1]) { x.beginPath(); x.moveTo(mid + s * 74, 0); x.lineTo(mid, 330); x.lineTo(mid + s * 120, 130); x.fill(); }
      for (let i = 0; i < 2; i++) { x.fillStyle = '#15181f'; x.beginPath(); x.arc(mid + 14, 380 + i * 66, 8, 0, TAU); x.fill(); }
    }
    for (let i = 0; i < 9000; i++) { x.fillStyle = R() > .5 ? 'rgba(255,255,255,.035)' : 'rgba(0,0,0,.05)'; x.fillRect(R() * w, R() * h, 2, 3); }
  });
}
const shell = (r, s, y, c, cut) => { // hair, beard and caps: part of a ball around the head
  const g = sculpt(ball(r, 30, 22), v => { v.x *= s[0]; v.y *= s[1]; v.z *= s[2]; if (cut) cut(v); });
  return paint(move(g, 0, y, 0), c);
};
const vc = o => std({ vertexColors: true, ...o });

/** full: seen from head to toe and walking around, so with legs and an adult's proportions. */
export function makePerson(k, full = false) {
  const L = LOOKS[k], woman = !!L.lash, root = new T.Group(), body = new T.Group(), head = new T.Group();
  root.add(body); root.scale.setScalar(1.1); body.add(head); head.position.y = 2.36; if (full) { head.scale.setScalar(.77); head.position.y = 2.29; body.scale.set(.93, 1, .93); }
  const long = woman || L.top === 'galabeya', legs = [];
  const skinMat = vc({ roughness: .58, envMapIntensity: .7 }), fabric = std({ map: cloth(L), roughness: .92, envMapIntensity: .5 }), soft = vc({ roughness: .88, envMapIntensity: .45, side: T.DoubleSide });

  // torso
  const W = woman ? .46 : L.old ? .55 : .52;
  const prof = woman
    ? [[.6, .2], [.56, .7], [.45, 1.12], [.42, 1.3], [.47, 1.52], [.49, 1.7], [.45, 1.84], [.31, 1.95], [.15, 2.02], [.12, 2.1]]
    : [[L.top === 'galabeya' ? .66 : .5, .2], [.55, .8], [.54 + (L.old ? .05 : 0), 1.12], [.53, 1.4], [.56, 1.64], [.5, 1.83], [.36, 1.95], [.17, 2.02], [.14, 2.1]];
  if (full) { if (long) { prof[0] = [prof[0][0] * .82, .2]; prof[1][0] *= .88; } else prof.splice(0, 2, [.4, .98], [.45, 1.02]); }
  const curve = new T.CatmullRomCurve3(prof.map(p => new T.Vector3(p[0], p[1], 0)));
  const torso = sculpt(lathe(curve.getPoints(30).map(p => [p.x, p.y]), 36), v => { v.z *= .66; const f = noise(v.x * 5 + k, v.y * 4, v.z * 5) - .5; v.x *= 1 + f * .05; v.z *= 1 + f * .09; });
  torso.rotateY(Math.PI);
  body.add(mesh(torso, fabric));

  if (full) for (const s of [-1, 1]) { // trousers and shoes, or just the feet under a long dress
    const l = new T.Group(), shin = new T.Group(), pants = { work: '#2e4a66', suit: '#343a47', hoodie: '#2b3648', apron: '#3a3f4a' }[L.top] || '#4a4238', shoe = move(sculpt(ball(.12, 14, 10), v => { v.x *= .72; v.y *= .55; v.z *= 1.5; if (v.y < -.02) v.y = -.02; }), 0, -.5, .07);
    l.position.set(s * .19, 1.06, 0); shin.position.y = -.5; if (!long) l.add(mesh(paint(move(rod(.2, .15, .56, 14), 0, -.25, 0), pants), soft)); shin.add(mesh(merge(long ? [paint(shoe, '#3a2a20')] : [paint(move(rod(.15, .115, .5, 14), 0, -.24, 0), pants), paint(shoe, '#2a211b')]), soft)); l.add(shin); root.add(l); legs.push({ l, shin, s });
  }

  const extra = [];
  if (L.top === 'plaid' || L.top === 'suit') for (const s of [-1, 1]) extra.push(paint(move(sculpt(box(.2, .1, .02), v => { v.x += v.y * s * .5; }), s * .1, 2, .15, -.5, s * .5, s * -.55), L.top === 'suit' ? '#f4f4f1' : L.c[0]));
  if (L.top === 'hoodie') extra.push(paint(move(new T.TorusGeometry(.24, .085, 10, 24), 0, 1.98, -.03, 1.25, 0, 0, [1, 1, 1]), L.c[0]));
  if (extra.length) body.add(mesh(merge(extra), soft));

  // arms: shoulder and elbow bend
  const arms = [-1, 1].map(s => {
    const a = new T.Group(), f = new T.Group();
    a.position.set(s * (W - .07), 1.72, 0); f.position.y = -.46;
    const sleeve = move(sculpt(pill(.125, .36), v => { const n = noise(v.x * 9, v.y * 9, v.z * 9 + k); v.x *= 1 + n * .08; }), 0, -.21, 0);
    a.add(mesh(sleeve, fabric), f);
    const bare = L.top === 'work' || L.top === 'apron' || L.top === 'plaid', low = move(rod(.112, .085, .4, 14), 0, -.2, 0);
    f.add(bare ? mesh(paint(low, L.skin), skinMat) : mesh(low, fabric));
    const h = [paint(move(ball(.1, 14, 10), 0, -.45, .01, 0, 0, 0, [.85, 1.1, .62]), L.skin)];
    for (let i = 0; i < 4; i++) h.push(paint(move(pill(.026, .1, 7), (i - 1.5) * .045, -.56, .025, -.25), L.skin));
    h.push(paint(move(pill(.028, .08, 7), -s * .09, -.47, .04, -.3, 0, -s * .6), L.skin));
    f.add(mesh(merge(h), skinMat));
    body.add(a); a.rotation.z = s * .12;
    return { a, f, s };
  });

  // head
  const skin = col(L.skin), blush = col(L.skin).lerp(col('#d5553f'), .34), shade = col(L.skin).multiplyScalar(.72);
  const skull = sculpt(ball(1, 40, 30), v => {
    const y = v.y; v.x *= .3 * (1 - .2 * smooth(0, -1, y)); v.z *= .32 * (1 - .05 * smooth(0, -1, y)); v.y *= .375;
    if (v.z > 0) { v.z -= .03 * Math.exp(-((Math.abs(v.x) - .115) ** 2 * 170 + (v.y - .035) ** 2 * 230)); v.z += .02 * Math.exp(-(v.x ** 2 * 120 + (v.y + .3) ** 2 * 150)) + .018 * Math.exp(-((Math.abs(v.x) - .15) ** 2 * 120 + (v.y + .09) ** 2 * 120)); }
  });
  paint(skull, (v, o) => {
    o.copy(skin); if (v.z > 0) o.lerp(blush, .75 * Math.exp(-((Math.abs(v.x) - .165) ** 2 * 110 + (v.y + .085) ** 2 * 130)));
    if (v.z > 0) o.lerp(shade, .42 * Math.exp(-((Math.abs(v.x) - .115) ** 2 * 300 + (v.y - .045) ** 2 * 420)));
    if (!woman && !L.beard && v.y < -.1) o.lerp(col('#5d5048'), .16 * smooth(-.1, -.22, v.y));
  });
  const S = g => paint(g, L.skin), hs = [skull];
  hs.push(S(move(sculpt(ball(.062, 16, 12), v => { v.y *= 1.5; v.z *= 1.05; if (v.y > 0) { v.x *= .72; v.z *= .8; } }), 0, -.045, .325, -.12)));
  for (const s of [-1, 1]) hs.push(S(move(ball(.034, 10, 8), s * .043, -.092, .325)), paint(move(ball(.075, 12, 10), s * .3, -.02, -.02, 0, s * .35, 0, [.45, 1.15, .8]), blush));
  hs.push(S(move(rod(.115, .15, .34, 16), 0, -.4, -.03)));
  head.add(mesh(merge(hs), skinMat));

  const eyeMat = std({ vertexColors: true, roughness: .12, envMapIntensity: 1.1 }), iris = ['#3b2414', '#5a3a1c', '#2c4a3a'][k % 3];
  const eyes = [-1, 1].map(s => {
    const e = new T.Group(); e.position.set(s * .113, .035, .262);
    const g = paint(ball(.058, 22, 18), (v, o) => { const d = Math.hypot(v.x, v.y); o.set('#f7f3ee'); if (v.z > 0) { if (d < .032) o.set(iris); if (d < .0165) o.set('#0b0807'); if (d > .03 && d < .034) o.multiplyScalar(.6); } });
    const b = mesh(g, eyeMat, 0), lid = mesh(paint(new T.SphereGeometry(.063, 18, 9, 0, TAU, 0, Math.PI / 2), woman ? shade : blush.clone().lerp(skin, .5)), skinMat, 0);
    lid.rotation.x = -.35; e.add(b, lid);
    if (L.lash) { const l = mesh(paint(new T.TorusGeometry(.064, .006, 6, 18, Math.PI), '#1a100c'), soft, 0); l.rotation.x = Math.PI / 2; lid.add(l); }
    head.add(e);
    return { e, b, lid };
  });
  const brows = [-1, 1].map(s => { const b = mesh(paint(tube([[-.062, -.006, 0], [0, .012, .012], [.062, -.008, -.012]], t => (woman ? .008 : .0145) * (1 - .55 * Math.abs(t * 2 - 1.1)), 10, 7), L.old ? '#a9a49b' : L.hc || '#2b1c14'), soft, 0); b.position.set(s * .115, .128, .306); head.add(b); return b; });

  // mouth: redrawn as the mood changes
  const lip = woman ? '#b4483f' : '#8f4a3b', mouth = new T.Group(), inner = mesh(new T.CircleGeometry(1, 20), std({ color: '#4a1614', roughness: .6 }), 0), teeth = mesh(new T.PlaneGeometry(1, 1), std({ color: '#f6f1e8', roughness: .3 }), 0);
  const line = mesh(paint(tube([[-.085, 0, -.022], [-.04, 0, .004], [0, 0, .012], [.04, 0, .004], [.085, 0, -.022]], t => .0115 * (1 - .5 * Math.abs(t * 2 - 1)), 16, 7), lip), vc({ roughness: .5 }), 0), rest = line.geometry.attributes.position.array.slice();
  mouth.add(inner, teeth, line); mouth.position.set(0, -.178, .3); inner.position.z = .004; teeth.position.z = .006; head.add(mouth);
  let shown = 9;
  const setMouth = m => {
    if (Math.abs(m - shown) < .02) return; shown = m;
    const p = line.geometry.attributes.position; for (let i = 0; i < p.count; i++) p.setY(i, rest[i * 3 + 1] + (rest[i * 3] ** 2 * 6.2 - .02) * m); p.needsUpdate = true;
    const open = clamp((m - .55) / .45); inner.visible = teeth.visible = open > .05; inner.scale.set(.062, .03 * open + .001, 1); inner.position.y = -.026 * m - .012; teeth.scale.set(.088, .016 * open, 1); teeth.position.y = -.012 * m + .001;
  };

  // hair, scarves, hats
  const hairy = amt => v => { const n = noise(v.x * 26, v.y * 26, v.z * 26) * amt; v.multiplyScalar(1 + n); };
  const hs2 = [];
  if (L.hair === 'short' || L.hair === 'side') hs2.push(shell(1, [.312, .375, .335], .035, L.hc, v => { hairy(.05)(v); if (v.z > .1 && v.y < .2) v.z = .1 + (v.z - .1) * .2; if (v.y < -.12) v.y = -.12 - (v.y + .12) * .1; if (L.hair === 'side' && v.y > .22) v.x += .03; v.z -= .025; }));
  if (L.hair === 'curly') { const R = rng(4); for (let i = 0; i < 92; i++) { const a = R() * TAU, u = R(), y = mix(-.1, .4, u), r = Math.sqrt(Math.max(0, 1 - ((y - .02) / .4) ** 2)); const x = Math.sin(a) * .31 * r, z = Math.cos(a) * .33 * r - .03; if (z > .12 && y < .24) continue; hs2.push(paint(move(ball(.062 + R() * .028, 8, 6), x, y, z), col(L.hc).multiplyScalar(.8 + R() * .8))); } }
  if (L.hair === 'long') { hs2.push(shell(1, [.33, .4, .34], .025, (v, o) => o.set(L.hc).multiplyScalar(.8 + noise(v.x * 40, v.y * 3, v.z * 40) * .7), v => { if (v.z > .1 && v.y < .23) v.z = .1 + (v.z - .1) * .15; v.z -= .02; }));
    hs2.push(paint(move(sculpt(new T.CylinderGeometry(.33, .4, .78, 32, 8, true, 1.15, TAU - 2.3), v => { v.z *= .82; const a = Math.atan2(v.x, v.z); const w = Math.sin(a * 15) * .012; v.x *= 1 + w; v.z *= 1 + w; }), 0, -.32, -.03), (v, o) => o.set(L.hc).multiplyScalar(.75 + noise(v.x * 40, v.y * 3, v.z * 40) * .8))); }
  if (L.hijab) {
    const c = (v, o) => o.set(L.hijab).multiplyScalar(.86 + .28 * noise(v.x * 6, v.y * 14, v.z * 6));
    hs2.push(shell(1, [.365, .43, .37], .015, c, v => { const f = Math.sin(v.y * 34 + v.x * 9) * .004; v.x += f; v.z += f; if (v.z > .1) { const d = (v.x / .245) ** 2 + ((v.y + .005) / .3) ** 2; if (d < 1) v.z = mix(v.z, .06, smooth(1, .55, d)); } v.z -= .015; }));
    const rim = []; for (let i = 0; i <= 28; i++) { const a = i / 28 * TAU; rim.push([Math.sin(a) * .243, Math.cos(a) * .305 + .012, .215 - Math.abs(Math.sin(a)) * .06 + Math.cos(a) * .015]); }
    hs2.push(paint(tube(rim, () => .03, 60, 9), c));
    hs2.push(paint(move(sculpt(lathe([[.23, .1], [.29, -.02], [.4, -.18], [.52, -.36], [.55, -.44], [.5, -.45]], 40), v => { v.z *= .78; const f = 1 + .05 * Math.sin(Math.atan2(v.x, v.z) * 9 + v.y * 9); v.x *= f; v.z *= f; }), 0, -.27, 0), c));
  }
  if (L.cap === 'taqiyah') hs2.push(paint(move(sculpt(new T.SphereGeometry(.345, 32, 12, 0, TAU, 0, 1.45), v => { v.y *= .72; }), 0, .15, -.02), (v, o) => o.set('#f5f1e6').multiplyScalar(.86 + .14 * (Math.sin(Math.atan2(v.x, v.z) * 24) * Math.sin(v.y * 90) > 0))));
  if (L.cap === 'cap') { hs2.push(paint(move(sculpt(new T.SphereGeometry(.35, 32, 12, 0, TAU, 0, 1.5), v => { v.y *= .8; }), 0, .14, -.02), '#2e4a66'), paint(move(sculpt(rod(.24, .25, .022, 28), v => { if (v.z < 0) v.z *= .2; v.y -= v.x * v.x * .9; }), 0, .155, .26, .16), '#24394f')); }
  if (L.beard) hs2.push(shell(1, [.29, .36, .325], -.012, (v, o) => o.set(L.beard).multiplyScalar(.82 + .4 * noise(v.x * 40, v.y * 40, v.z * 40)), v => { hairy(.07)(v); const m = (v.x / .1) ** 2 + ((v.y + .165) / .042) ** 2; if (v.y > -.1 - Math.abs(v.x) * -.42 || (v.z > 0 && m < 1)) v.multiplyScalar(.82); }));
  if (L.stache || L.beard) for (const s of [-1, 1]) hs2.push(paint(tube([[s * .004, -.125, .345], [s * .05, -.133, .332], [s * .1, -.152, .292]], t => .021 * (1 - t * .75), 10, 8), L.beard || L.hc));
  if (hs2.length) head.add(mesh(merge(hs2.map(g => g.index ? g : g)), soft));
  if (L.glasses) { const g = []; for (const s of [-1, 1]) g.push(move(new T.TorusGeometry(.078, .009, 8, 26), s * .113, .03, .335), move(rod(.006, .006, .32, 6), s * .245, .04, .18, Math.PI / 2, 0, s * -.25)); g.push(move(rod(.007, .007, .07, 6), 0, .04, .345, 0, 0, Math.PI / 2)); head.add(mesh(merge(g.map(x => paint(x, '#2a2320'))), std({ vertexColors: true, metalness: .5, roughness: .3 }), 1)); }

  let crown = null;
  const person = {
    root, look: k, mood: 1, want: 1, act: '', t: Math.random() * 9, blink: 2, phase: Math.random() * 9,
    vip(on) { // a gold star badge: worth double, less patient
      if (on && !crown) { const sh = new T.Shape(); for (let i = 0; i < 10; i++) { const r = i % 2 ? .048 : .105, a = i / 10 * TAU; sh[i ? 'lineTo' : 'moveTo'](Math.sin(a) * r, Math.cos(a) * r); } crown = mesh(new T.ExtrudeGeometry(sh, { depth: .02, bevelSize: .012, bevelThickness: .012, bevelSegments: 2 }), std({ color: '#f2b632', metalness: .9, roughness: .22 }), 1); crown.position.set(.24, 1.6, .345); body.add(crown); }
      if (crown) crown.visible = on;
    },
    /** mood 1 pleased … −1 furious; pose: walk, wait, bag, storm */
    update(dt, pose, mood, rush) {
      this.t += dt; const t = this.t + this.phase; this.mood += (mood - this.mood) * Math.min(1, dt * 6); const m = this.mood;
      const walking = pose === 'walk' || pose === 'storm' || pose === 'bagwalk', step = t * (pose === 'storm' ? 13 : 10);
      body.position.y = walking ? Math.abs(Math.sin(step)) * .06 : Math.sin(t * 1.8) * .008 + (this.hop > 0 ? Math.sin(clamp(1 - this.hop / .5) * Math.PI) * .2 : 0);
      if (this.hop > 0) this.hop -= dt;
      body.rotation.z = walking ? Math.sin(step) * .035 : Math.sin(t * .9) * .012;
      const shake = this.no > 0 ? Math.sin(this.no * 34) * .32 * Math.min(1, this.no * 3) : 0; if (this.no > 0) this.no -= dt;
      head.rotation.set(m < -.2 ? .02 : -.09 + Math.sin(t * .7) * .02, shake + Math.sin(t * .43) * .1 * (m > -.2 ? 1 : .3), Math.sin(t * .6) * .03 + (m < -.3 ? Math.sin(t * 20) * .006 : 0));
      setMouth(m < 0 ? m : m * .95);
      brows.forEach((b, i) => { const s = i ? 1 : -1; b.position.y = .125 + (m > .5 ? .014 * m : 0) - (m < 0 ? -m * .022 : 0); b.rotation.z = s * (m < 0 ? -m * -.5 : -.06) * -1 * (m < 0 ? 1 : 1); });
      const stride = Math.min(1, dt * 12); legs.forEach(({ l, shin, s }) => { const a = walking ? Math.sin(step + (s > 0 ? 0 : Math.PI)) : 0; l.rotation.x += (a * (long ? .28 : .62) - l.rotation.x) * stride; shin.rotation.x += ((walking ? Math.max(0, -Math.cos(step + (s > 0 ? 0 : Math.PI))) * .8 : 0) - shin.rotation.x) * stride; });
      this.blink -= dt; if (this.blink < -.14) this.blink = 1.6 + Math.random() * 3.4;
      const shut = this.blink < 0 ? Math.sin(-this.blink / .14 * Math.PI) : 0;
      eyes.forEach(({ b, lid }, i) => { lid.rotation.x = -.72 + shut * 1.8 + (m < 0 ? -m * .55 : m > .8 ? .3 : 0); b.rotation.set(-.2, Math.sin(t * .43 + 1) * .16, 0); });
      arms.forEach(({ a, f, s }) => {
        let ax = .1, az = s * .12, fx = -.25;
        if (pose === 'bagwalk' || pose === 'bag') { ax = -.55; fx = -1.25; az = s * -.1; }
        else if (walking) { ax = Math.sin(step + (s > 0 ? Math.PI : 0)) * .5; fx = -.5; }
        else if (m < -.35) { ax = -.25; fx = -1.1 + (s > 0 ? Math.max(0, Math.sin(t * 9)) * .28 : 0); az = s * .34; }
        else if (m < .25 && s > 0) { ax = -.55; fx = -1.5 + Math.sin(t * 2) * .05; az = -.12; }
        else { ax = -.38; fx = -.95 + Math.sin(t * 1.4 + s) * .04; az = s * .16; }
        const q = Math.min(1, dt * 9); a.rotation.x += (ax - a.rotation.x) * q; a.rotation.z += (az - a.rotation.z) * q; f.rotation.x += (fx - f.rotation.x) * q;
      });
    }, hop: 0, no: 0,
  };
  return person;
}
export { canvas };
