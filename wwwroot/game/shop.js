// The shop you walk around in: one room open to the street, built once and kept in step with shopsim.js.
import { T, TAU, ball, box, canvas, clamp, col, lathe, merge, mesh, mix, move, noise, paint, rng, rod, sculpt, smooth, std, texture, tube } from './kit.js';
import { NAMES, pile } from './fruit.js';
import { makeTuk, sign, wood } from './world.js';
import { BIKE, COUNTER, SPILLS, SPOT_X, STAND_X, STAND_Z } from './shopsim.js';

const FONT = "'Baloo Bhaijaan 2',Tahoma,sans-serif", M = v => v / 1000;
const LIGHT = [ // morning, noon, sunset, night
  { sun: '#ffe9c8', si: 2.5, hemi: 1.0, env: .55, lamp: 0, exp: 1.0 }, { sun: '#fff4e0', si: 3.0, hemi: 1.1, env: .62, lamp: 0, exp: .98 },
  { sun: '#ffb978', si: 2.5, hemi: .8, env: .46, lamp: .55, exp: 1.02 }, { sun: '#8fa6e0', si: .75, hemi: .55, env: .3, lamp: 1, exp: 1.12 },
];

export function makeShop(renderer, fruits, environment) {
  const scene = new T.Scene(), camera = new T.PerspectiveCamera(40, 1, .5, 60); scene.background = col('#cdb79a'); scene.environment = environment;
  const sun = new T.DirectionalLight('#fff', 3), hemi = new T.HemisphereLight('#f2f4ff', '#a98a66', 1); sun.position.set(-5, 11, 8.5); sun.target.position.set(0, 0, -.2); sun.castShadow = true; sun.shadow.mapSize.set(2048, 2048); sun.shadow.bias = -.0005; sun.shadow.normalBias = .025; sun.shadow.radius = 4;
  Object.assign(sun.shadow.camera, { left: -7, right: 7, top: 7, bottom: -7, near: 1, far: 26 }); scene.add(sun, sun.target, hemi);
  // the big plain surfaces fill the screen, so they get the cheapest shading there is; the lift stands in for the reflections they skip
  const matte = (o, lift = 1.55) => { const m = new T.MeshLambertMaterial(o); m.color.multiplyScalar(lift); return m; };
  const put = (m, x, y, z, ry = 0) => { m.position.set(x, y, z); m.rotation.y = ry; scene.add(m); return m; };

  // floor: old cement tiles, the kind in every downtown shop
  const tiles = texture(512, 512, (x, w) => {
    const s = w / 4, R = rng(5); for (let i = 0; i < 4; i++) for (let j = 0; j < 4; j++) {
      const a = i * s, b = j * s; x.fillStyle = '#d9ccb4'; x.fillRect(a, b, s, s); x.fillStyle = '#c2a487'; for (const [p, q] of [[0, 0], [s, 0], [0, s], [s, s]]) { x.beginPath(); x.moveTo(a + p, b + q); x.arc(a + p, b + q, s * .3, 0, TAU); x.fill(); }
      x.fillStyle = '#d9ccb4'; for (const [p, q] of [[0, 0], [s, 0], [0, s], [s, s]]) { x.beginPath(); x.arc(a + p, b + q, s * .2, 0, TAU); x.fill(); }
      x.save(); x.beginPath(); x.rect(a, b, s, s); x.clip(); x.translate(a + s / 2, b + s / 2); x.fillStyle = '#b0ab98'; for (let k = 0; k < 4; k++) { x.rotate(Math.PI / 2); x.beginPath(); x.ellipse(s * .17, 0, s * .15, s * .065, 0, 0, TAU); x.fill(); } x.fillStyle = '#c2a487'; x.beginPath(); x.arc(0, 0, s * .05, 0, TAU); x.fill(); x.restore();
      x.fillStyle = `rgba(60,40,20,${R() * .09})`; x.fillRect(a, b, s, s); x.strokeStyle = 'rgba(80,60,40,.35)'; x.lineWidth = 2; x.strokeRect(a, b, s, s);
    } for (let i = 0; i < 2600; i++) { x.fillStyle = R() > .5 ? 'rgba(255,250,235,.07)' : 'rgba(70,45,25,.07)'; x.fillRect(R() * w, R() * w, 1 + R() * 5, 1 + R() * 3); }
  }, { repeat: [5, 4.6] });
  put(mesh(new T.PlaneGeometry(9.2, 8.4).rotateX(-Math.PI / 2), matte({ map: tiles }), 2), 0, 0, -.55);
  const pave = texture(512, 256, (x, w, h) => { x.fillStyle = '#b3a894'; x.fillRect(0, 0, w, h); const R = rng(9); for (let i = 0; i < 4200; i++) { x.fillStyle = R() > .5 ? 'rgba(255,245,225,.1)' : 'rgba(60,45,30,.1)'; x.fillRect(R() * w, R() * h, 1 + R() * 4, 1 + R() * 3); } x.strokeStyle = 'rgba(70,55,40,.4)'; x.lineWidth = 3; for (let i = 0; i <= 8; i++) { x.beginPath(); x.moveTo(i * 64, 0); x.lineTo(i * 64, h); x.stroke(); } for (let i = 0; i <= 4; i++) { x.beginPath(); x.moveTo(0, i * 64); x.lineTo(w, i * 64); x.stroke(); } }, { repeat: [6, 1] });
  put(mesh(new T.PlaneGeometry(34, 2.1).rotateX(-Math.PI / 2), matte({ map: pave }), 2), 0, -.01, 4.68);
  put(mesh(box(34, .14, .16), std({ color: '#cfc6b4', roughness: .9 }), 2), 0, -.075, 5.8);
  put(mesh(new T.PlaneGeometry(34, 9).rotateX(-Math.PI / 2), matte({ map: texture(256, 256, (x, w) => { x.fillStyle = '#5b5955'; x.fillRect(0, 0, w, w); const R = rng(3); for (let i = 0; i < 5000; i++) { x.fillStyle = R() > .5 ? 'rgba(255,255,255,.06)' : 'rgba(0,0,0,.1)'; x.fillRect(R() * w, R() * w, 2, 2); } }, { repeat: [14, 4] }) }), 2), 0, -.14, 10.3);
  // the threshold
  put(mesh(box(9.4, .05, .22), std({ color: '#8f8471', roughness: .6 }), 2), 0, .005, 3.66);

  const oak = std({ map: wood('#a8713f', '#4b2a12', 512, 256, 1), roughness: .6 }), pale = std({ map: wood('#c99b63', '#7a4d22'), roughness: .8 }), dark = std({ map: wood('#6f4528', '#2e170a'), roughness: .65 });
  // walls: tiled below, plaster above
  const wall = (w) => texture(1024, 512, (x, W, H) => {
    x.fillStyle = '#efe3cb'; x.fillRect(0, 0, W, H); const R = rng(w | 3); for (let i = 0; i < 1500; i++) { x.fillStyle = R() > .5 ? 'rgba(255,255,255,.1)' : 'rgba(120,85,45,.05)'; x.fillRect(R() * W, R() * H, 6 + R() * 50, 2 + R() * 14); }
    const y0 = H * .6, n = Math.round(w / .24), t = W / n; for (let r = 0; r < 5; r++) for (let i = 0; i < n + 1; i++) { const g = 60 + R() * 12; x.fillStyle = `hsl(158,${18 + R() * 7}%,${g * .62}%)`; x.fillRect(i * t - (r % 2) * t / 2 + 1, y0 + 14 + r * 39, t - 2, 37); x.fillStyle = 'rgba(255,255,255,.16)'; x.fillRect(i * t - (r % 2) * t / 2 + 3, y0 + 16 + r * 39, t - 6, 5); }
    x.fillStyle = '#7d4d2c'; x.fillRect(0, y0, W, 13); x.fillStyle = 'rgba(60,35,15,.16)'; x.fillRect(0, y0 - 5, W, 5);
  });
  const H = 3.9, back = mesh(box(9.5, H, .16), [oak, oak, std({ color: '#8a6a4c' }), oak, matte({ map: wall(9.4) }, 1.35), oak], 2); put(back, 0, H / 2, -4.78);
  for (const s of [-1, 1]) { const w = mesh(box(8.3, H, .16), [oak, oak, std({ color: '#8a6a4c' }), oak, matte({ map: wall(8.2) }, 1.35), std({ color: '#c9ad86' })], 2); put(w, s * 4.68, H / 2, -.55, -s * Math.PI / 2); put(mesh(box(.3, H + .1, .3), dark), s * 4.68, H / 2, 3.66); }
  // the name over the storeroom
  const name = mesh(box(4.1, .72, .1), [dark, dark, dark, dark, std({ map: texture(1024, 180, (x, w, h) => { x.fillStyle = '#7a2f12'; x.fillRect(0, 0, w, h); const R = rng(2); for (let i = 0; i < 90; i++) { x.fillStyle = 'rgba(30,8,0,.13)'; x.fillRect(0, R() * h, w, 1 + R() * 2); } x.strokeStyle = '#e8bd6c'; x.lineWidth = 6; x.strokeRect(13, 13, w - 26, h - 26); x.fillStyle = '#ffe9bd'; x.font = `800 112px ${FONT}`; x.textAlign = 'center'; x.textBaseline = 'middle'; x.direction = 'rtl'; x.fillText('فكهاني العبد', w / 2, h / 2 + 8); }), roughness: .6 }), dark]); put(name, 0, 3.2, -4.62);
  const glowMat = std({ color: '#fff0d2', emissive: '#ffc27a', emissiveIntensity: .2 }), arm = []; for (const x of [-3.4, 3.4]) { arm.push(paint(move(rod(.02, .02, .3, 6), x, 3.2, -4.55, Math.PI / 2), '#2f2620'), paint(move(rod(.05, .15, .16, 16), x, 3.2, -4.36), '#2f2620')); put(mesh(ball(.09, 14, 10), glowMat, 0), x, 3.1, -4.36); }
  // a clock whose hands follow the day
  const clock = new T.Group(); clock.add(mesh(rod(.3, .3, .06, 36).rotateX(Math.PI / 2), dark, 1)); const dial = mesh(new T.CircleGeometry(.26, 36), std({ map: texture(256, 256, (x, w) => { x.fillStyle = '#fbf6ea'; x.fillRect(0, 0, w, w); x.fillStyle = '#2f2019'; for (let i = 0; i < 12; i++) { x.save(); x.translate(128, 128); x.rotate(i * TAU / 12); x.fillRect(-(i % 3 ? 2 : 4), -116, i % 3 ? 4 : 8, i % 3 ? 14 : 24); x.restore(); } }), roughness: .4 }), 0); dial.position.z = .035; clock.add(dial);
  const hand = (l, w) => { const h = mesh(box(w, l, .01).translate(0, l / 2 - .02, 0), std({ color: '#2f2019' }), 0); h.position.z = .045; clock.add(h); return h; }; const hourHand = hand(.14, .02), minuteHand = hand(.21, .013); put(clock, -2.75, 3.2, -4.66);
  // shelf of jars and a woven basket: things a shop collects
  arm.push(paint(move(box(1.7, .05, .28), 2.95 - .2, 2.62, -4.56), '#6f4528')); const jar = ['#c9821f', '#8c2f0c', '#d9a441', '#7a8f3a', '#a83a20', '#e0b554']; for (let i = 0; i < 6; i++) arm.push(paint(move(rod(.085, .085, .2, 14), 2.1 + i * .25, 2.75, -4.55), jar[i]), paint(move(rod(.09, .09, .04, 14), 2.1 + i * .25, 2.87, -4.55), '#efe6d2'));
  scene.add(mesh(merge(arm), std({ vertexColors: true, roughness: .45 })));

  // crates
  const slats = [], C = (w, h, d, x, y, z) => slats.push(move(box(w, h, d), x, y, z)); for (let i = 0; i < 2; i++) { C(.98, .115, .022, 0, .1 + i * .14, .4); C(.98, .115, .022, 0, .1 + i * .14, -.4); C(.022, .115, .8, .49, .1 + i * .14, 0); C(.022, .115, .8, -.49, .1 + i * .14, 0); } for (const x of [-.455, .455]) for (const z of [-.365, .365]) C(.05, .3, .05, x, .16, z); C(.96, .03, .78, 0, .015, 0);
  const crateGeo = merge(slats);
  const heap = (k, seed) => { const g = pile(k, fruits[k], seed), m = g.children[0], total = m.count; m.frustumCulled = false; g.children.slice(1).forEach(h => g.remove(h)); return { g, set: f => { m.count = f <= 0 ? 0 : Math.max(1, Math.ceil(total * clamp(f))); } }; };
  const crate = (k, seed) => { const g = new T.Group(), h = heap(k, seed); g.add(mesh(crateGeo, pale)); h.g.position.y = .03; g.add(h.g); g.userData.set = h.set; return g; };

  // price boards: name, price and how much is left
  const board = () => { const cv = canvas(320, 170, () => { }), tx = new T.CanvasTexture(cv); tx.colorSpace = T.SRGBColorSpace; tx.anisotropy = 4; let was = ''; return { tx, set(title, price, tone) { const key = title + price + tone; if (key === was) return; was = key; const x = cv.getContext('2d'); x.fillStyle = tone === 'off' ? '#5c5348' : '#1f2a26'; x.fillRect(0, 0, 320, 170); x.strokeStyle = '#a8713f'; x.lineWidth = 14; x.strokeRect(5, 5, 310, 160); x.textAlign = 'center'; x.textBaseline = 'middle'; x.direction = 'rtl'; x.fillStyle = '#f6efe0'; x.font = `800 60px ${FONT}`; x.fillText(title, 160, price ? 56 : 90); if (price) { x.fillStyle = tone === 'hot' ? '#ff9d7a' : tone === 'low' ? '#9fe0a8' : '#ffd77e'; x.font = `800 62px ${FONT}`; x.fillText(price, 160, 119); } tx.needsUpdate = true; } }; };
  const stands = STAND_X.map((sx, k) => {
    const g = new T.Group(); g.position.set(M(sx), 0, M(STAND_Z[k])); scene.add(g);
    g.add(at(mesh(box(1.5, .5, .92), dark), 0, .27, -.02), at(mesh(box(1.56, .06, 1.02), oak), 0, .55, 0)); for (const x of [-.5, 0, .5]) g.add(at(mesh(box(.42, .36, .03), oak), x, .28, .45));
    const crates = [-1, 1].map(s => { const c = crate(k, k * 31 + s + 2); c.scale.setScalar(.74); c.position.set(s * .375, .64, .03); c.rotation.x = .26; g.add(c); return c; });
    const b = board(), post = mesh(box(.04, .62, .04), dark), face = mesh(box(.68, .36, .03), [dark, dark, dark, dark, new T.MeshStandardMaterial({ map: b.tx, roughness: .8 }), dark]); post.position.set(0, .95, -.44); face.position.set(0, 1.38, -.42); face.rotation.x = -.3; g.add(post, face);
    return { g, crates, b, kg: -1, bump: 0 };
  });
  function at(m, x, y, z) { m.position.set(x, y, z); return m; }

  // storeroom along the back
  const spots = SPOT_X.map((sx, k) => {
    const g = new T.Group(); g.position.set(M(sx), 0, -4.2); scene.add(g); g.add(at(mesh(box(.92, .1, .8), dark), 0, .05, 0));
    const boxes = []; for (let i = 0; i < 6; i++) { const c = mesh(crateGeo, pale); c.scale.set(.84, .84, .84); c.position.set((i % 2 ? .02 : -.02), .1 + i * .255, 0); c.rotation.y = (i % 2 ? .05 : -.04); g.add(c); boxes.push(c); }
    const h = heap(k, k * 17 + 5); h.g.scale.setScalar(.84); g.add(h.g); const b = board(), face = mesh(box(.6, .32, .03), [dark, dark, dark, dark, new T.MeshStandardMaterial({ map: b.tx, roughness: .8 }), dark], 1); face.position.set(0, 2.05, -.42); g.add(face);
    return { g, boxes, h, b, kg: -1 };
  });

  // counter: marble top, till, scale, phone and paper bags
  const cx = M(COUNTER[0] + COUNTER[2]) / 2, cz = M(COUNTER[1] + COUNTER[3]) / 2, counter = new T.Group(); counter.position.set(cx, 0, cz); scene.add(counter);
  const marble = std({ map: texture(256, 512, (x, w, h) => { x.fillStyle = '#eeeae2'; x.fillRect(0, 0, w, h); const R = rng(14); for (let i = 0; i < 26; i++) { x.strokeStyle = `rgba(110,100,95,${.08 + R() * .2})`; x.lineWidth = .6 + R() * 2.2; x.beginPath(); let a = R() * w, b = R() * h; x.moveTo(a, b); for (let k = 0; k < 7; k++) { a += (R() - .4) * 60; b += (R() - .3) * 60; x.lineTo(a, b); } x.stroke(); } }), roughness: .16, envMapIntensity: 1.1 });
  counter.add(at(mesh(box(.6, .92, 1.5), dark), 0, .46, 0), at(mesh(box(.76, .07, 1.66), marble), 0, .955, 0)); for (let i = 0; i < 4; i++) counter.add(at(mesh(box(.03, .66, .32), oak), -.31, .48, -.56 + i * .375));
  const brass = std({ color: '#d9a441', metalness: 1, roughness: .26 }), steel = std({ color: '#cfd3d6', metalness: .9, roughness: .28 }), redM = std({ color: '#a93a27', roughness: .35 }), black = std({ color: '#262322', roughness: .5 });
  counter.add(at(mesh(box(.34, .13, .36), redM), -.05, 1.06, .1), at(mesh(lathe([[0, 0], [.2, .012], [.27, .06], [.285, .065], [.26, .045], [0, -.01]], 32), brass), -.05, 1.17, .1));
  const till = new T.Group(); till.position.set(.08, .99, -.5); till.rotation.y = Math.PI / 2; till.add(at(mesh(box(.42, .14, .38), black), 0, .07, 0), at(mesh(box(.4, .02, .2), steel), 0, .15, .06)); const face = mesh(box(.32, .2, .03), [black, black, black, black, new T.MeshBasicMaterial({ map: sign('0', 128, 80, '#10201a', '#7dffb8', 54) }), black]); face.position.set(0, .28, -.1); face.rotation.x = -.35; till.add(face); counter.add(till);
  const phone = new T.Group(); phone.position.set(.12, .99, .58); phone.add(at(mesh(sculpt(box(.24, .1, .22, 1, 1, 1), v => { if (v.y > 0) { v.x *= .8; v.z *= .7; } }), redM), 0, .05, 0)); const receiver = mesh(merge([rod(.028, .028, .22, 10).rotateZ(Math.PI / 2), move(ball(.05, 12, 8), -.12, -.01, 0), move(ball(.05, 12, 8), .12, -.01, 0)]), redM); receiver.position.y = .13; phone.add(receiver); counter.add(phone);
  const kraft = std({ map: texture(128, 160, (x, w, h) => { x.fillStyle = '#c99f69'; x.fillRect(0, 0, w, h); x.fillStyle = '#a8401c'; x.textAlign = 'center'; x.direction = 'rtl'; x.font = `800 30px ${FONT}`; x.fillText('فكهاني', w / 2, 76); x.fillText('العبد', w / 2, 108); }), roughness: .95 }), bagGeo = sculpt(new T.BoxGeometry(.5, .62, .32, 5, 6, 4), v => { const t = v.y / .62 + .5; v.z *= 1 + Math.sin(t * Math.PI) * .22; v.x += (noise(v.y * 8, v.z * 8, 3) - .5) * .035; }).translate(0, .31, 0), makeBag = () => mesh(bagGeo, kraft, 1);
  for (const [z, r] of [[.42, .2], [.3, -.15]]) { const b = makeBag(); b.scale.setScalar(.36); b.position.set(.24, .99, z - .02); b.rotation.y = Math.PI / 2 + r; counter.add(b); }
  // the mat where you stand to serve
  const mat = put(mesh(new T.PlaneGeometry(1.05, 1.5).rotateX(-Math.PI / 2), std({ map: texture(256, 360, (x, w, h) => { x.fillStyle = '#7a2f12'; x.fillRect(0, 0, w, h); x.strokeStyle = '#e8bd6c'; x.lineWidth = 7; x.strokeRect(16, 16, w - 32, h - 32); x.save(); x.translate(w / 2, h / 2); x.fillStyle = '#ffe9bd'; x.font = `800 58px ${FONT}`; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText('الكاشير', 0, 4); x.restore(); }), roughness: 1 }), 2), 3.45, .012, 2.3);

  // the street side: plants, a sleeping cat and the delivery bike
  const out = []; for (const x of [-4.5, 4.5]) { out.push(paint(move(rod(.24, .17, .38, 16), x, .19, 4.05), '#a9552f')); const R = rng(x * 9 | 0 || 4); for (let i = 0; i < 20; i++) out.push(paint(move(ball(.13, 8, 6), x + (R() - .5) * .46, .46 + R() * .55, 4.05 + (R() - .5) * .4, 0, 0, 0, [1, .8, 1]), ['#567d3c', '#6d934a', '#466b33'][i % 3])); }
  scene.add(mesh(merge(out), std({ vertexColors: true, roughness: .9 })));
  const fur = (v, o) => o.set(Math.sin(v.x * 30) > .5 ? '#6f6a62' : '#8f897e'), cat = new T.Group(); cat.add(mesh(merge([paint(sculpt(ball(.2, 20, 14), v => { v.x *= 1.35; v.y *= .62; }), fur), paint(move(ball(.105, 14, 10), .25, .02, .08), fur), paint(move(sculpt(new T.ConeGeometry(.035, .07, 6), () => { }), .22, .12, .05), '#6f6a62'), paint(move(new T.ConeGeometry(.035, .07, 6), .3, .11, .1), '#6f6a62'), paint(tube([[-.24, -.03, .02], [-.22, -.05, .18], [-.02, -.06, .24], [.12, -.06, .22]], t => .036 * (1 - t * .45), 18, 8), fur)]), std({ vertexColors: true, roughness: 1 }), 1)); put(cat, 3.9, .12, 4.35, -.5);
  const bike = new T.Group(); { const p = [], w = '#1c1a18', r = '#b43a1f', s = '#b9bdbf'; for (const x of [-.55, .55]) p.push(paint(move(new T.TorusGeometry(.27, .065, 10, 26), x, .32, 0), w), paint(move(rod(.1, .1, .1, 14), x, .32, 0, Math.PI / 2), s)); p.push(paint(tube([[-.5, .55, 0], [-.1, .62, 0], [.2, .66, 0], [.42, .86, 0]], () => .09, 16, 10), r), paint(move(box(.55, .1, .24), -.18, .74, 0), '#2d2521'), paint(move(rod(.02, .02, .6, 8), .47, .62, 0, 0, 0, .28), s), paint(move(rod(.018, .018, .62, 8), .4, .98, 0, Math.PI / 2), w), paint(move(ball(.08, 12, 8), .5, .84, 0), '#fff2cc'), paint(move(box(.42, .4, .42), -.55, 1.0, 0), '#d9822b'), paint(move(box(.44, .04, .44), -.55, 1.21, 0), '#a8571a'), paint(move(rod(.05, .05, .3, 8), -.05, .34, .1, 0, 0, Math.PI / 2), s)); bike.add(mesh(merge(p), std({ vertexColors: true, roughness: .4 }))); } bike.scale.setScalar(1.1); put(bike, M(BIKE[0]) - .1, 0, M(BIKE[1]) + .75, .12);
  const tuk = makeTuk(); tuk.scale.setScalar(1.05); put(tuk, 40, -.14, 8.6);

  // a splash of juice, and the arrow that shows a beginner where to go
  const splash = new T.Group(); splash.add(mesh(sculpt(new T.CircleGeometry(.42, 40).rotateX(-Math.PI / 2), v => { const a = Math.atan2(v.z, v.x), r = 1 + .22 * Math.sin(a * 5) + .13 * Math.sin(a * 9 + 1); v.x *= r; v.z *= r * .85; }), new T.MeshPhysicalMaterial({ color: '#d2691e', roughness: .08, transparent: true, opacity: .8, clearcoat: 1, depthWrite: false }), 0)); const peel = mesh(fruits[1].geo, fruits[1].mat, 0); peel.scale.set(.11, .11, .05); peel.rotation.set(-1.4, 0, .6); peel.position.set(.12, .05, .05); splash.add(peel); splash.position.y = .02; splash.visible = false; scene.add(splash);
  const pin = new T.Group(); const pinMat = new T.MeshBasicMaterial({ color: '#e5702a', transparent: true, opacity: .9, depthTest: false }), ring = mesh(new T.RingGeometry(.42, .52, 40).rotateX(-Math.PI / 2), pinMat, 0), cone = mesh(new T.ConeGeometry(.16, .3, 20).rotateX(Math.PI), pinMat, 0); ring.position.y = .03; pin.add(ring, cone); pin.visible = false; pin.renderOrder = 5; scene.add(pin);

  // soft round shadows under people: the real shadow map only redraws when the goods change
  const blobMat = new T.MeshBasicMaterial({ map: texture(64, 64, (x) => { const g = x.createRadialGradient(32, 32, 4, 32, 32, 31); g.addColorStop(0, 'rgba(30,15,5,.5)'); g.addColorStop(.55, 'rgba(30,15,5,.26)'); g.addColorStop(1, 'rgba(30,15,5,0)'); x.clearRect(0, 0, 64, 64); x.fillStyle = g; x.fillRect(0, 0, 64, 64); }), transparent: true, depthWrite: false }), blobGeo = new T.PlaneGeometry(1.05, .85).rotateX(-Math.PI / 2);
  const bits = new T.InstancedMesh(new T.PlaneGeometry(.05, .07), std({ side: T.DoubleSide, roughness: .5 }), 90), pool = [], ob = new T.Object3D(); bits.frustumCulled = false; bits.count = 0; scene.add(bits);

  let time = 0, tukAt = 5, ringing = 0, lightAt = -1, dirty = true; const focus = new T.Vector3(0, 0, 0), colA = new T.Color(); let D = 14, half = 3, first = true;
  const light = f => { if (Math.abs(f - lightAt) < .004) return; lightAt = f; const i = Math.min(2, Math.floor(f * 3)), t = clamp(f * 3 - i), a = LIGHT[i], b = LIGHT[i + 1], L = k => mix(a[k], b[k], t); sun.color.set(a.sun).lerp(colA.set(b.sun), t); sun.intensity = L('si'); hemi.intensity = L('hemi'); scene.environmentIntensity = L('env'); renderer.toneMappingExposure = L('exp'); const n = L('lamp'); hemi.color.set('#f2f4ff').lerp(colA.set('#ffcf98'), n * .75); hemi.intensity += n * .8; glowMat.emissiveIntensity = .2 + n * 4; };
  light(.2);
  return {
    scene, camera, stands, spots, makeBag, makeCrate: k => { const c = crate(k, k * 13 + 1); c.userData.set(1); c.traverse(m => { m.castShadow = false; }); return c; }, counter, bike, sun,
    blob: () => mesh(blobGeo, blobMat, 0),
    burst(p, n, colors, up = 2) { for (let i = 0; i < n && pool.length < 90; i++) pool.push({ p: p.clone(), v: new T.Vector3((Math.random() - .5) * 2, up + Math.random() * 1.3, (Math.random() - .5) * 2), r: Math.random() * 9, l: .8 + Math.random() * .5, c: col(colors[i % colors.length]) }); },
    enter() { dirty = true; lightAt = -1; first = true; renderer.shadowMap.autoUpdate = false; },
    exit() { renderer.shadowMap.autoUpdate = true; },
    light,
    /** Puts the goods where the rules say they are. */
    goods(s, price) {
      stands.forEach((st, k) => {
        const on = k < s.open; st.b.set(on ? NAMES[k] : 'قريب', on ? price(k) + ' ج' : '', on ? (s.level[k] > 2 ? 'hot' : s.level[k] < 1 ? 'low' : '') : 'off'); if (st.kg === s.stand[k] && st.cap === s.cap) return; if (s.stand[k] > st.kg && st.kg >= 0) st.bump = 1; st.kg = s.stand[k]; st.cap = s.cap; const f = st.kg / s.cap * 2; st.crates[0].userData.set(f); st.crates[1].userData.set(f - 1); dirty = true;
      });
      spots.forEach((sp, k) => { const on = k < s.open, kg = s.store[k]; sp.b.set(on ? NAMES[k] : 'قريب', on ? kg + ' كجم' : '', on ? '' : 'off'); if (sp.kg === kg) return; sp.kg = kg; const n = Math.min(6, Math.ceil(kg / 10)); sp.boxes.forEach((b, i) => { b.visible = i < n; }); sp.h.set(kg ? 1 - (n * 10 - Math.min(60, kg)) / 12 : 0); sp.h.g.position.y = .125 + (n - 1) * .255; dirty = true; });
    },
    spill(i) { splash.visible = i >= 0; if (i >= 0) splash.position.set(M(SPILLS[i][0]), .02, M(SPILLS[i][1])); },
    ring(on) { ringing = on; }, pin(x, z, y = 1.9) { pin.visible = x != null; if (x != null) { pin.position.set(x, 0, z); pin.userData.y = y; } },
    hands(hour) { hourHand.rotation.z = -hour / 12 * TAU; minuteHand.rotation.z = -(hour % 1) * TAU; },
    resize(w, h) { const a = w / h; camera.aspect = a; camera.fov = 36; const wide = a > 1 ? Math.max(9.6, 7.4 * a) : mix(5.5, 8, clamp((a - .46) / .5)); D = wide / 2 / a / Math.tan(camera.fov / 2 * Math.PI / 180); half = wide / 2; camera.updateProjectionMatrix(); first = true; },
    /** The camera walks with you but never shows what is behind the walls. */
    follow(x, z, dt, slowly) { const lim = Math.max(0, 5.2 - half), tx = clamp(x, -lim, lim), tz = clamp(z - .1, -1.35, 2.45); const k = first ? 1 : 1 - Math.exp(-dt * (slowly ? 1.2 : 5)); focus.x += (tx - focus.x) * k; focus.z += (tz - focus.z) * k; first = false; const p = .92; camera.position.set(focus.x, .5 + Math.sin(p) * D, focus.z + Math.cos(p) * D); camera.lookAt(focus.x, .5, focus.z); },
    update(dt) {
      time += dt; if (dirty) { renderer.shadowMap.needsUpdate = true; dirty = false; }
      stands.forEach(s => { if (s.bump > 0) { s.bump = Math.max(0, s.bump - dt * 4); const k = 1 + Math.sin(s.bump * Math.PI) * .05; s.crates.forEach(c => { c.scale.set(.74 * k, .74 * (2 - k), .74 * k); }); } });
      receiver.position.y = .13 + (ringing ? Math.abs(Math.sin(time * 26)) * .035 : 0); receiver.rotation.z = ringing ? Math.sin(time * 40) * .12 : 0; cat.scale.y = 1 + Math.sin(time * 1.7) * .035;
      if (pin.visible) { cone.position.y = pin.userData.y + Math.sin(time * 4) * .12; cone.rotation.y = time * 2; ring.scale.setScalar(1 + Math.sin(time * 4) * .08); }
      if ((tukAt -= dt) < 0) { tuk.position.x = 13; tuk.rotation.y = Math.PI; tukAt = 14 + Math.random() * 14; } if (tuk.position.x > -14) { tuk.position.x -= dt * 4.6; tuk.position.y = -.14 + Math.abs(Math.sin(time * 14)) * .015; }
      for (let i = pool.length - 1; i >= 0; i--) { const b = pool[i]; b.l -= dt; if (b.l <= 0) { pool.splice(i, 1); continue; } b.v.y -= dt * 6; b.p.addScaledVector(b.v, dt); b.r += dt * 9; } bits.count = pool.length; pool.forEach((b, i) => { ob.position.copy(b.p); ob.rotation.set(b.r, b.r * 1.3, b.r * .6); ob.scale.setScalar(Math.min(1, b.l * 2)); ob.updateMatrix(); bits.setMatrixAt(i, ob.matrix); bits.setColorAt(i, b.c); }); bits.instanceMatrix.needsUpdate = true; if (bits.instanceColor) bits.instanceColor.needsUpdate = true;
    },
  };
}
