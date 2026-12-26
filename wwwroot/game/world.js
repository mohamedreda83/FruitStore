import { T, TAU, ball, box, canvas, clamp, col, lathe, merge, mesh, mix, move, noise, paint, pill, rng, rod, sculpt, smooth, std, texture, tube } from './kit.js';
import { NAMES, pile } from './fruit.js';

const FONT = "'Baloo Bhaijaan 2',Tahoma,sans-serif";
export const wood = (base, dark, w = 512, h = 256, seams = 0) => texture(w, h, (x) => {
  x.fillStyle = base; x.fillRect(0, 0, w, h); const R = rng(base.charCodeAt(2) * 31 + h);
  for (let i = 0; i < 170; i++) { x.strokeStyle = dark + (R() > .7 ? '55' : '22'); x.lineWidth = .6 + R() * 1.8; const y = R() * h, a = 2 + R() * 6, f = .006 + R() * .01; x.beginPath(); for (let k = 0; k <= w; k += 16) x.lineTo(k, y + Math.sin(k * f + i) * a); x.stroke(); }
  for (let i = 0; i < 5; i++) { const a = R() * w, b = R() * h; for (let r = 11; r > 1; r -= 2.4) { x.strokeStyle = dark + '66'; x.beginPath(); x.ellipse(a, b, r * 1.9, r, 0, 0, TAU); x.stroke(); } }
  for (let i = 1; i <= seams; i++) { x.fillStyle = 'rgba(30,14,6,.55)'; x.fillRect(0, i * h / (seams + 1) - 2, w, 3); x.fillStyle = 'rgba(255,230,190,.18)'; x.fillRect(0, i * h / (seams + 1) + 1, w, 2); }
}, { repeat: [1, 1] });
export const sign = (text, w, h, bg, fg, size, more) => texture(w, h, x => { x.fillStyle = bg; x.fillRect(0, 0, w, h); if (more) more(x, w, h); x.fillStyle = fg; x.font = `800 ${size}px ${FONT}`; x.textAlign = 'center'; x.textBaseline = 'middle'; x.direction = 'rtl'; x.fillText(text, w / 2, h / 2 + size * .06); });

export function makeTuk() {
  const tuk = new T.Group(); { const y = '#e8b22c', k = '#26231f', p = [paint(move(box(1.7, .5, 1), 0, .55, 0), k), paint(move(sculpt(box(1.9, .9, 1.02, 1, 1, 1), v => { if (v.y > 0) v.x *= .82; }), 0, 1.1, 0), y), paint(move(box(1.65, .14, 1.08), -.05, 1.62, 0), k), paint(move(box(.62, .52, 1.05), -.35, 1.2, 0), '#4a5a60'), paint(move(box(.42, .5, 1.05), .42, 1.2, 0), '#6d8087'), paint(move(ball(.1, 10, 8), 1, .75, 0), '#fff4d0')]; for (const [x, z] of [[-.6, .48], [-.6, -.48], [.72, 0]]) p.push(paint(move(rod(.27, .27, .14, 18), x, .27, z, Math.PI / 2), '#191715'), paint(move(rod(.12, .12, .16, 12), x, .27, z, Math.PI / 2), '#b9b4aa')); tuk.add(mesh(merge(p), std({ vertexColors: true, roughness: .4 }), 1)); }
  return tuk;
}

/** Light through the day: a new part of it every few levels. */
const DAY = [
  { sky: ['#7fb6dd', '#dcebf0', '#f7ead2'], sun: '#fff0d6', si: 3.1, hemi: 1.05, env: .62, fog: '#dfe6e2', night: 0, exp: 1.0, pos: [-4.5, 8, 6.5] },
  { sky: ['#6aa3d4', '#f3d9a8', '#fbc788'], sun: '#ffdca4', si: 3.3, hemi: .95, env: .58, fog: '#ecd9b6', night: .15, exp: 1.0, pos: [-6.5, 6.2, 6] },
  { sky: ['#51629c', '#e58f6a', '#ffc07a'], sun: '#ffb273', si: 2.7, hemi: .78, env: .46, fog: '#d69c7c', night: .6, exp: 1.03, pos: [-7.5, 4.8, 5.5] },
  { sky: ['#141d3d', '#2f3a68', '#6d5570'], sun: '#a9bdf5', si: 1.15, hemi: .55, env: .3, fog: '#39406a', night: 1, exp: 1.12, pos: [5, 8, 6] },
];

/** What shiny things reflect: a small bright room, baked once and shared by both games. */
export function makeEnvironment(renderer) {
  const room = new T.Scene(), glow = (c, i) => new T.MeshBasicMaterial({ color: col(c).multiplyScalar(i), side: T.DoubleSide });
  room.add(new T.Mesh(ball(20, 24, 12), new T.ShaderMaterial({ side: T.BackSide, fragmentShader: 'varying vec3 p;void main(){float h=normalize(p).y;vec3 c=mix(vec3(.55,.42,.30),vec3(.95,.97,1.05),smoothstep(-.25,.35,h));gl_FragColor=vec4(c*.9,1.);}', vertexShader: 'varying vec3 p;void main(){p=position;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}' })));
  for (const [x, y, z, w, h, i] of [[-7, 9, 8, 7, 4, 9], [8, 7, 6, 4, 5, 4], [0, 12, -3, 9, 3, 5]]) { const m = new T.Mesh(new T.PlaneGeometry(w, h), glow('#fff3df', i)); m.position.set(x, y, z); m.lookAt(0, 0, 0); room.add(m); }
  const pm = new T.PMREMGenerator(renderer), tx = pm.fromScene(room, .03).texture; pm.dispose(); return tx;
}

export function makeWorld(renderer, fruits, environment) {
  const scene = new T.Scene(), camera = new T.PerspectiveCamera(50, 1, .1, 90);
  scene.fog = new T.Fog('#dfe6e2', 15, 46);

  scene.environment = environment;

  const sun = new T.DirectionalLight('#fff', 3), hemi = new T.HemisphereLight('#e6f0ff', '#9a7a58', 1);
  sun.castShadow = true; sun.shadow.mapSize.set(1536, 1536); sun.shadow.bias = -.0006; sun.shadow.normalBias = .02; sun.shadow.radius = 5;
  Object.assign(sun.shadow.camera, { left: -5.2, right: 5.2, top: 5, bottom: -4.6, near: 1, far: 22 });
  sun.target.position.set(0, 1, -.4); scene.add(sun, sun.target, hemi);
  const lamp = new T.PointLight('#ffc27a', 0, 9, 1.6); lamp.position.set(0, 4, .4); scene.add(lamp);

  // sky
  const skyMat = new T.ShaderMaterial({ side: T.BackSide, depthWrite: false, fog: false, uniforms: { a: { value: col('#fff') }, b: { value: col('#fff') }, c: { value: col('#fff') }, n: { value: 0 }, t: { value: 0 } },
    vertexShader: 'varying vec3 p;void main(){p=normalize(position);gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
    fragmentShader: `varying vec3 p;uniform vec3 a,b,c;uniform float n,t;
      float h(vec2 q){return fract(sin(dot(q,vec2(127.1,311.7)))*43758.5);}float s(vec2 q){vec2 i=floor(q),f=fract(q);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y);}
      void main(){float y=clamp(p.y*1.7,0.,1.);vec3 k=mix(c,b,smoothstep(0.,.35,y));k=mix(k,a,smoothstep(.25,.95,y));
      vec2 q=p.xz/(p.y+.25)*1.6+vec2(t*.01,0);float f=s(q)*.5+s(q*2.1)*.3+s(q*4.3)*.2;k=mix(k,mix(vec3(1),c,.25),smoothstep(.52,.85,f)*.6*(1.-n*.75)*smoothstep(.02,.2,p.y));
      vec2 g=floor(p.xy*170.);k+=step(.9975,h(g))*n*smoothstep(.1,.4,p.y);gl_FragColor=vec4(k,1.);
      #include <tonemapping_fragment>
      #include <colorspace_fragment>
      }` });
  const sky = new T.Mesh(ball(70, 32, 16), skyMat); scene.add(sky);

  // street
  const road = std({ map: texture(512, 512, (x, w) => { x.fillStyle = '#a89d8c'; x.fillRect(0, 0, w, w); const R = rng(8); for (let i = 0; i < 9000; i++) { x.fillStyle = R() > .5 ? 'rgba(255,245,225,.09)' : 'rgba(60,45,30,.1)'; x.fillRect(R() * w, R() * w, 1 + R() * 4, 1 + R() * 3); } x.strokeStyle = 'rgba(70,55,40,.35)'; x.lineWidth = 3; for (let i = 0; i <= 4; i++) { x.beginPath(); x.moveTo(0, i * 128); x.lineTo(w, i * 128); x.stroke(); for (let k = 0; k < 4; k++) { x.beginPath(); x.moveTo(k * 128 + i % 2 * 64, i * 128); x.lineTo(k * 128 + i % 2 * 64, i * 128 + 128); x.stroke(); } } }, { repeat: [12, 9] }), roughness: .95 });
  const ground = mesh(new T.PlaneGeometry(60, 44).rotateX(-Math.PI / 2), road, 2); ground.position.z = -14; scene.add(ground);

  const front = k => texture(512, 176, (x, w, h) => {
    const Q = rng(k * 5 + 2); x.fillStyle = '#46352a'; x.fillRect(0, 0, w, h);
    for (let y = 0; y < 3; y++) { x.fillStyle = '#6b4e37'; x.fillRect(0, 46 + y * 44, w, 7); for (let i = 6; i < w; i += 15 + Q() * 9) { const t = 15 + Q() * 19; x.fillStyle = ['#b9824d', '#8fa07a', '#c9b27c', '#9a5a43', '#6f8a93', '#d8c9a4'][Q() * 6 | 0]; x.fillRect(i, 46 + y * 44 - t, 11, t); } }
    x.fillStyle = 'rgba(200,225,235,.16)'; x.fillRect(0, 0, w, h); x.fillStyle = '#e6d8bb'; for (const p of [0, .32, .5, .66, .985]) x.fillRect(p * w, 0, 8, h); x.fillRect(0, 0, w, 9); x.fillStyle = '#5b4030'; x.fillRect(.33 * w, 9, .16 * w, h); x.fillStyle = 'rgba(190,215,225,.4)'; x.fillRect(.35 * w, 22, .12 * w, 84); x.fillStyle = '#d9b15a'; x.fillRect(.46 * w, 112, 7, 16);
  });
  const lit = []; // windows and bulbs that come on in the evening
  const R = rng(21), fronts = [['#d9b98c', 3.9, 7.4], ['#c98f6d', 3.4, 9], ['#e4d3b2', 4.2, 6.6], ['#b7a58c', 3.6, 8.4], ['#d8a77b', 3.8, 7], ['#e8dcc4', 3.7, 9.4], ['#c7a684', 4, 7.6]];
  let bx = -13.6;
  const trims = [];
  fronts.forEach(([c, w, h], k) => {
    const rows = Math.round(h / 1.75) - 1, cols = 2 + (w > 3.8), draw = night => (x, W, H) => {
      const px = W / w, dark = night ? '#000' : c; x.fillStyle = dark; x.fillRect(0, 0, W, H);
      const Q = rng(k * 7 + 3);
      if (!night) for (let i = 0; i < 1500; i++) { x.fillStyle = Q() > .5 ? 'rgba(255,240,215,.07)' : 'rgba(70,40,20,.06)'; x.fillRect(Q() * W, Q() * H, 3 + Q() * 26, 1 + Q() * 9); }
      const Z = rng(k * 13 + 5);
      for (let r = 0; r < rows; r++) for (let i = 0; i < cols; i++) {
        const cx = (i + .5) * W / cols, cy = (r + .62) * 1.7 * px, ww = .62 * px, hh = 1.0 * px, on = Z() > .42, shut = Z() > .6;
        if (night) { if (on && !shut) { x.fillStyle = Z() > .5 ? '#ffcf80' : '#ffb95e'; x.fillRect(cx - ww / 2, cy - hh / 2, ww, hh); } else Z(); continue; } Z();
        x.fillStyle = 'rgba(255,248,232,.75)'; x.fillRect(cx - ww / 2 - 7, cy - hh / 2 - 7, ww + 14, hh + 14);
        if (shut) { x.fillStyle = ['#4f7d78', '#7a5636', '#5c7a94'][k % 3]; x.fillRect(cx - ww / 2, cy - hh / 2, ww, hh); x.fillStyle = 'rgba(0,0,0,.2)'; for (let y = 0; y < hh; y += 7) x.fillRect(cx - ww / 2, cy - hh / 2 + y, ww, 2.5); x.fillRect(cx - 1.5, cy - hh / 2, 3, hh); }
        else { const g = x.createLinearGradient(0, cy - hh / 2, 0, cy + hh / 2); g.addColorStop(0, '#55707f'); g.addColorStop(1, '#2c3a44'); x.fillStyle = g; x.fillRect(cx - ww / 2, cy - hh / 2, ww, hh); x.fillStyle = 'rgba(255,255,255,.17)'; x.beginPath(); x.moveTo(cx - ww / 2, cy); x.lineTo(cx + ww * .1, cy - hh / 2); x.lineTo(cx + ww * .35, cy - hh / 2); x.lineTo(cx - ww / 2, cy + hh * .3); x.fill(); x.fillStyle = '#efe6d3'; x.fillRect(cx - 2, cy - hh / 2, 4, hh); }
      }
    };
    const TW = 256, TH = Math.round(256 * h / w), m = std({ map: texture(TW, TH, draw(false)), emissiveMap: texture(TW, TH, draw(true)), emissive: '#fff', emissiveIntensity: 0, roughness: .95, envMapIntensity: .35 }); lit.push([m, 1.5]);
    const z = -13 - (k % 2) * .9, b = mesh(box(w, h, 5), [std({ color: c }), std({ color: c }), std({ color: c }), std({ color: c }), m, m], 2); b.position.set(bx + w / 2, h / 2, z - 2.5); scene.add(b);
    trims.push(paint(move(box(w + .3, .22, .5), bx + w / 2, h, z), '#f0e4cb'), paint(move(box(w + .12, .12, .3), bx + w / 2, 1.95, z), '#f0e4cb'));
    for (let r = 1; r < rows; r++) if ((r + k) % 2) { // balcony
      const y = h - (r + .62) * 1.7 - .62, x0 = bx + (k % 2 ? .27 : .73) * w; trims.push(paint(move(box(1.35, .1, .7), x0, y, z + .33), '#eee0c4'));
      for (let i = 0; i < 9; i++) trims.push(paint(move(rod(.017, .017, .5, 5), x0 - .62 + i * .155, y + .28, z + .65), '#4a4038')); trims.push(paint(move(box(1.3, .045, .045), x0, y + .54, z + .65), '#4a4038'));
      if (r % 2) for (let i = 0; i < 4; i++) trims.push(paint(move(box(.24, .34, .015), x0 - .45 + i * .3, y + .33, z + .7), ['#fff', '#c96f5c', '#6f94ad', '#eac468'][(i + k) % 4]));
    }
    const names = ['مخبز البركة', 'قهوة المعلم', 'صيدلية', 'بقالة النور', 'مكتبة', 'عصير قصب', 'ترزي'], sc = ['#7d4a2a', '#3d5a50', '#2f7a5b', '#a3402f', '#39506f', '#5f7d2e', '#6d4660'];
    const shop = mesh(new T.PlaneGeometry(w * .84, .55), std({ map: sign(names[k], 512, 84, sc[k], '#fff3da', 56), emissive: '#fff', emissiveMap: sign(names[k], 512, 84, '#000', '#ffdf9e', 56), emissiveIntensity: 0, roughness: .8 }), 0); shop.position.set(bx + w / 2, 1.63, z + .06); scene.add(shop); lit.push([shop.material, 1.3]);
    const door = mesh(new T.PlaneGeometry(w * .8, 1.32), std({ map: front(k), emissive: '#ffb765', emissiveMap: front(k), emissiveIntensity: 0, roughness: .6 }), 0); door.position.set(bx + w / 2, .68, z + .04); scene.add(door); lit.push([door.material, .8]);
    bx += w + .06;
  });
  // life on the pavement: plants, a café corner and lamp posts
  for (const [x, z, s] of [[-3.1, -12.2, 1], [-.35, -12.2, .8], [3.2, -12.1, 1.1], [-7.4, -12.2, 1], [7.7, -12.3, .9]]) { trims.push(paint(move(rod(.24 * s, .17 * s, .36 * s, 14), x, .18 * s, z), '#b5643c')); const Q = rng(x * 40 | 0 || 7); for (let i = 0; i < 16; i++) trims.push(paint(move(ball(.13 * s, 7, 5), x + (Q() - .5) * .5 * s, (.45 + Q() * .5) * s, z + (Q() - .5) * .4 * s, 0, 0, 0, [1, .8, 1]), ['#567d3c', '#6d934a', '#466b33'][i % 3])); }
  for (const x of [1.35, 5.3]) { trims.push(paint(move(rod(.42, .42, .05, 20), x, .72, -11.5), '#a9713f'), paint(move(rod(.04, .05, .7, 8), x, .36, -11.5), '#3d332b')); for (const s of [-1, 1]) trims.push(paint(move(rod(.2, .2, .05, 14), x + s * .66, .44, -11.4), '#c25a2c'), paint(move(rod(.03, .03, .42, 6), x + s * .66, .21, -11.4), '#3d332b'), paint(move(box(.36, .4, .04), x + s * .7, .72, -11.62), '#c25a2c')); }
  const heads = []; for (const x of [-2.25, 3.75]) { trims.push(paint(move(rod(.045, .075, 3.5, 10), x, 1.75, -9.6), '#3a352f'), paint(move(rod(.2, .11, .12, 12), x, 3.86, -9.6), '#3a352f')); heads.push(move(ball(.15, 14, 10), x, 3.66, -9.6)); }
  const headMat = std({ color: '#fff4dc', emissive: '#ffc46b', emissiveIntensity: .1 }); scene.add(mesh(merge(heads), headMat, 0)); lit.push([headMat, 5, .1]);
  // a minaret beyond the roofs
  trims.push(paint(move(rod(.5, .62, 9, 8), 4.6, 6.5, -21), '#e6d5b4'), paint(move(rod(.85, .6, .45, 8), 4.6, 11, -21), '#f0e2c5'), paint(move(rod(.36, .44, 2.6, 8), 4.6, 12.4, -21), '#e6d5b4'), paint(move(rod(.62, .4, .3, 8), 4.6, 13.7, -21), '#f0e2c5'), paint(move(sculpt(ball(.46, 16, 12), v => { v.y *= 1.5; }), 4.6, 14.4, -21), '#5f8f83'), paint(move(rod(.03, .03, .9, 6), 4.6, 15.4, -21), '#e0b554'));
  scene.add(mesh(merge(trims), std({ vertexColors: true, roughness: .95, envMapIntensity: .35 }), 2));
  const palm = (x, z, h, r) => { const p = [paint(tube([[0, 0, 0], [.1, h * .5, 0], [.32, h, 0]], t => mix(.2, .12, t) + Math.sin(t * 90) * .008, 40, 9), (v, o) => o.set('#8a6b48').multiplyScalar(.8 + .35 * (Math.sin(v.y * 24) > 0)))];
    for (let i = 0; i < 15; i++) { const g = sculpt(new T.PlaneGeometry(.62, 2.5, 6, 9).translate(0, 1.25, 0), v => { const t = v.y / 2.5, k = v.x; v.x *= Math.sin(Math.PI * clamp(t * .93 + .07)) * (.85 + .15 * Math.sin(v.y * 40)); v.z = -t * t * 1.5 - Math.abs(k) * .5; v.y *= 1 - t * .2; }); p.push(move(paint(g, i % 3 ? '#54793a' : '#6b8a45'), .32, h, 0, .85 + i % 3 * .3, i / 15 * TAU, 0)); }
    const m = mesh(merge(p), std({ vertexColors: true, side: T.DoubleSide, roughness: .85, envMapIntensity: .4 }), 2); m.position.set(x, 0, z); m.rotation.y = r; scene.add(m); return m; };
  const palms = [palm(-4.9, -10.4, 5.6, 0), palm(6.3, -10.8, 6.3, 2)];
  // a tuk-tuk crosses the street now and then
  const tuk = makeTuk(); tuk.position.set(40, 0, -8.6); scene.add(tuk);

  // the stall
  const plank = wood('#a8713f', '#4b2a12', 1024, 256, 2), pale = wood('#c99b63', '#7a4d22'), dark = wood('#7b4c2a', '#331a0a');
  const top = std({ map: plank, roughness: .55 }), slat = std({ map: pale, roughness: .8 }), beam = std({ map: dark, roughness: .7 });
  const put = (m, x, y, z, rx = 0) => { m.position.set(x, y, z); m.rotation.x = rx; scene.add(m); return m; };
  put(mesh(box(11, .12, 1.35), top), 0, 1.06, -.42);
  put(mesh(box(11, 1, .1), beam), 0, .5, -1);
  put(mesh(box(11, .12, 3.1), beam), 0, .52, 1.65, .3);
  put(mesh(box(11, .16, .08), slat), 0, 1.02, .28);
  for (const x of [-4.4, 4.4]) { put(mesh(box(.2, 6, .2), beam), x, 3, -.9); }
  const cloth = sculpt(new T.PlaneGeometry(9.4, 2.6, 60, 10).rotateX(-Math.PI / 2), v => { const t = (v.z + 1.3) / 2.6; v.y = t * .75 - Math.sin(t * Math.PI) * .1 + Math.sin(v.x * 4.2) * .012; });
  const stripes = texture(512, 64, (x, w, h) => { for (let i = 0; i < 16; i++) { x.fillStyle = i % 2 ? '#f6efe0' : '#c25a2c'; x.fillRect(i * w / 16, 0, w / 16, h); } });
  const awnMat = std({ map: stripes, side: T.DoubleSide, roughness: .95, emissive: '#fff', emissiveMap: stripes, emissiveIntensity: .5 }), awn = mesh(cloth, awnMat, 0); put(awn, 0, 4.72, .15);
  const sh = new T.Shape(); sh.moveTo(-4.7, 0); sh.lineTo(4.7, 0); for (let i = 16; i > 0; i--) { const a = -4.7 + i * 9.4 / 16, b = a - 9.4 / 16; sh.lineTo(a, -.22); sh.quadraticCurveTo((a + b) / 2, -.62, b, -.22); } sh.lineTo(-4.7, 0);
  const vg = new T.ShapeGeometry(sh, 8), u = vg.attributes.uv; for (let i = 0; i < u.count; i++) u.setXY(i, (vg.attributes.position.getX(i) + 4.7) / 9.4, .5);
  const val = put(mesh(vg, awnMat, 0), 0, 4.72, -1.15);
  // bulbs along the edge
  const bulbs = [], wire = []; for (let i = 0; i < 9; i++) { const x = -3.6 + i * .9, y = 4.02 - .16 * Math.sin((i + .5) * 2.1) ** 2; wire.push([x, y + .12, -.95]); bulbs.push(move(sculpt(ball(.075, 12, 10), v => { v.y *= 1.25; }), x, y, -.95)); }
  const bulbMat = std({ color: '#fff3d6', emissive: '#ffb85a', emissiveIntensity: .25, roughness: .25 }); scene.add(mesh(merge(bulbs), bulbMat, 0)); lit.push([bulbMat, 4.5, .25]);
  scene.add(mesh(paint(tube([[-4.4, 4.5, -.95], ...wire, [4.4, 4.5, -.95]], () => .011, 90, 5), '#2b2320'), std({ vertexColors: true }), 0));

  // crates
  const slatG = [], C = (w, h, d, x, y, z, rz = 0) => slatG.push(move(box(w, h, d), x, y, z, 0, 0, rz));
  for (let i = 0; i < 2; i++) { C(.98, .115, .022, 0, .1 + i * .14, .4); C(.98, .115, .022, 0, .1 + i * .14, -.4); C(.022, .115, .8, .49, .1 + i * .14, 0); C(.022, .115, .8, -.49, .1 + i * .14, 0); }
  for (const x of [-.455, .455]) for (const z of [-.365, .365]) C(.05, .3, .05, x, .16, z); C(.96, .03, .78, 0, .015, 0);
  const crateGeo = merge(slatG), hit = [], crates = [], board = std({ roughness: .9 });
  const layCrate = (k, x, y, z, rx, main) => {
    const g = new T.Group(); g.position.set(x, y, z); g.rotation.x = rx; g.scale.setScalar(.9); g.add(mesh(crateGeo, slat)); const heap = pile(k, fruits[k], k * 31 + (main ? 0 : 9)); heap.position.y = .03; g.add(heap); scene.add(g);
    const h = new T.Mesh(box(1, .85, .95)); h.position.y = .32; h.visible = false; h.userData = { crate: k }; g.add(h); hit.push(h);
    if (!main) return;
    const tag = mesh(box(.66, .25, .018), [slat, slat, slat, slat, std({ map: sign(NAMES[k], 336, 120, '#fbf5e6', '#3a2417', 84, (x, w, h) => { x.strokeStyle = '#c25a2c'; x.lineWidth = 9; x.strokeRect(7, 7, w - 14, h - 14); }), roughness: .9 }), slat], 1); tag.position.set(0, .235, .46); tag.rotation.x = -.62; g.add(tag);
    const cover = mesh(sculpt(new T.PlaneGeometry(1.08, .92, 18, 16).rotateX(-Math.PI / 2), v => { const e = Math.max(Math.abs(v.x) / .54, Math.abs(v.z) / .46); v.y = .5 - e * e * .15 + (noise(v.x * 5 + k, 2, v.z * 5) - .5) * .13; }), std({ map: texture(256, 256, (x, w) => { x.fillStyle = '#8c7a5c'; x.fillRect(0, 0, w, w); for (let i = 0; i < w; i += 4) { x.fillStyle = 'rgba(50,35,15,.17)'; x.fillRect(i, 0, 2, w); x.fillStyle = 'rgba(255,240,205,.1)'; x.fillRect(0, i, w, 2); } }), side: T.DoubleSide, roughness: 1 })); g.add(cover);
    crates[k] = { g, heap, cover, tag, base: g.position.clone(), dip: 0 };
  };
  for (let k = 0; k < 8; k++) layCrate(k, 1.395 - (k % 4) * .93, k < 4 ? .33 : .62, k < 4 ? 2.02 : 1.14, .3, true);
  // fuller sides for wide screens: more of the fruit that is always open, so every crate in sight works
  for (let i = 0; i < 4; i++) { const s = i % 2 ? 1 : -1; layCrate([1, 2, 2, 1][i], s * 2.42, i < 2 ? .33 : .62, i < 2 ? 2.02 : 1.14, .3); layCrate([0, 3, 3, 0][i], s * 3.36, i < 2 ? .33 : .62, i < 2 ? 2.02 : 1.14, .3); }
  // bananas hung from the frame
  for (const [x, y] of [[-2.15, 3.35], [2.2, 3.42]]) { const b = mesh(fruits[1].geo, fruits[1].mat); b.scale.setScalar(.38); put(b, x, y, -.85); const l = mesh(rod(.008, .008, .7, 5), std({ color: '#7b6546' }), 0); put(l, x, y + .68, -.85); }

  // scale
  const brass = new T.MeshPhysicalMaterial({ color: '#d9a441', metalness: 1, roughness: .24, clearcoat: .3 }), steel = std({ color: '#d5d8da', metalness: .95, roughness: .22 }), enamel = new T.MeshPhysicalMaterial({ color: '#a93a27', roughness: .32, clearcoat: .8, clearcoatRoughness: .2 });
  const scale = new T.Group(); scale.position.set(0, 1.12, -.36); scene.add(scale);
  const bodyG = sculpt(new T.BoxGeometry(.92, .3, .52, 10, 4, 6), v => { const t = v.y / .3 + .5; v.x *= 1 - t * .16; v.z *= 1 - t * .2; const e = Math.pow(Math.abs(v.x) / .46, 8) * .02; v.z *= 1 - e; }); const sb = mesh(bodyG, enamel); sb.position.y = .17; scale.add(sb);
  for (const x of [-.36, .36]) for (const z of [-.18, .18]) { const f = mesh(rod(.045, .05, .04), beam); f.position.set(x, .02, z); scale.add(f); }
  const screenCv = canvas(320, 112, () => { }), screenTx = new T.CanvasTexture(screenCv); screenTx.colorSpace = T.SRGBColorSpace;
  const face = mesh(new T.PlaneGeometry(.5, .175), new T.MeshBasicMaterial({ map: screenTx, toneMapped: false }), 0); face.position.set(0, .17, .262); face.rotation.x = -.17; scale.add(face);
  const frame = mesh(merge([box(.56, .225, .02)]), brass); frame.position.set(0, .17, .247); frame.rotation.x = -.17; scale.add(frame);
  const pan = new T.Group(); pan.position.y = .4; scale.add(pan);
  const dish = mesh(lathe([[0, 0], [.3, .012], [.47, .055], [.56, .13], [.585, .135], [.565, .118], [.47, .035], [.3, -.01], [0, -.02]], 48), brass); dish.material.side = T.DoubleSide; pan.add(dish); const neck = mesh(rod(.07, .09, .12), steel); neck.position.y = -.06; pan.add(neck);
  const weigh = kg => { const x = screenCv.getContext('2d'); x.fillStyle = '#10201a'; x.fillRect(0, 0, 320, 112); x.fillStyle = 'rgba(120,255,190,.05)'; for (let i = 0; i < 112; i += 4) x.fillRect(0, i, 320, 1); x.fillStyle = '#7dffb8'; x.shadowColor = '#3dff9a'; x.shadowBlur = 12; x.textBaseline = 'middle'; x.textAlign = 'left'; x.font = '700 82px Consolas,monospace'; x.fillText(kg.toFixed(1).padStart(4), 6, 60); x.font = `700 40px ${FONT}`; x.textAlign = 'right'; x.fillText('كجم', 310, 64); x.shadowBlur = 0; screenTx.needsUpdate = true; };
  weigh(0);
  const panHit = new T.Mesh(box(1.25, .95, .8)); panHit.position.y = .5; panHit.visible = false; panHit.userData = { pan: true }; scale.add(panHit); hit.push(panHit);

  // tea
  const tea = new T.Group(); tea.position.set(1.5, 1.12, -.3); scene.add(tea);
  const tray = mesh(lathe([[0, .01], [.33, .01], [.37, .045], [.385, .045], [.36, 0], [0, 0]], 36), steel); tea.add(tray); tray.material.side = T.DoubleSide;
  const cups = [-.13, .15].map((x, i) => { const g = new T.Group(); g.position.set(x, .02, i ? -.06 : .06); const liquid = mesh(lathe([[0, .02], [.075, .02], [.082, .1], [.088, .25], [0, .25]], 24), new T.MeshPhysicalMaterial({ color: '#8c2f0c', roughness: .08, clearcoat: 1, transparent: true, opacity: .93, emissive: '#7a2205', emissiveIntensity: .35 }), 1), glass = mesh(lathe([[0, 0], [.088, 0], [.096, .1], [.106, .34], [.1, .34], [.09, .1], [.08, .02]], 24), new T.MeshPhysicalMaterial({ color: '#fff', roughness: .04, transparent: true, opacity: .24, envMapIntensity: 2, side: T.DoubleSide, depthWrite: false }), 0); const mint = mesh(merge([paint(move(sculpt(new T.PlaneGeometry(.1, .16, 3, 4), v => { v.x *= 1 - Math.abs(v.y) * 6 > 0 ? 1 - Math.abs(v.y) * 6 : 0; }), 0, .31, .02, -.7, .4), '#4f9440'), paint(move(sculpt(new T.PlaneGeometry(.1, .16, 3, 4), v => { v.x *= Math.max(0, 1 - Math.abs(v.y) * 6); }), .03, .3, -.02, -.9, 2.3), '#3d7d33')]), std({ vertexColors: true, side: T.DoubleSide }), 0); g.add(liquid, glass, mint); tea.add(g); return g; });
  const teaHit = new T.Mesh(box(.95, .7, .7)); teaHit.position.y = .25; teaHit.visible = false; teaHit.userData = { tea: true }; tea.add(teaHit); hit.push(teaHit);
  const steamMat = new T.ShaderMaterial({ transparent: true, depthWrite: false, uniforms: { t: { value: 0 } }, vertexShader: 'varying vec2 u;uniform float t;void main(){u=uv;vec3 p=position;p.x+=sin(uv.y*7.-t*2.4)*.03*uv.y;gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);}', fragmentShader: 'varying vec2 u;uniform float t;void main(){float a=smoothstep(.5,.0,abs(u.x-.5))*smoothstep(0.,.2,u.y)*smoothstep(1.,.3,u.y)*(.6+.4*sin(u.y*13.-t*3.));gl_FragColor=vec4(1.,1.,1.,a*.26);}' });
  cups.forEach(c => { const s = mesh(new T.PlaneGeometry(.17, .5), steamMat, 0); s.position.y = .56; c.add(s); });
  // paper bags waiting on the other side
  const kraft = texture(256, 320, (x, w, h) => { x.fillStyle = '#c99f69'; x.fillRect(0, 0, w, h); const Q = rng(6); for (let i = 0; i < 2600; i++) { x.fillStyle = Q() > .5 ? 'rgba(255,235,200,.09)' : 'rgba(90,55,20,.08)'; x.fillRect(Q() * w, Q() * h, 1 + Q() * 10, 1); } x.fillStyle = '#a8401c'; x.textAlign = 'center'; x.direction = 'rtl'; x.font = `800 58px ${FONT}`; x.fillText('فكهاني', w / 2, 150); x.fillText('العبد', w / 2, 212); x.lineWidth = 5; x.strokeStyle = '#a8401c'; x.strokeRect(22, 84, w - 44, 158); });
  const bagGeo = sculpt(new T.BoxGeometry(.5, .62, .32, 8, 10, 6), v => { const t = v.y / .62 + .5; v.z *= 1 + Math.sin(t * Math.PI) * .22; v.x += (noise(v.y * 8, v.z * 8, 3) - .5) * .035; v.z += (noise(v.x * 8, v.y * 8, 7) - .5) * .04; if (t > .95) v.y += Math.sin(v.x * 34) * .012; }).translate(0, .31, 0), bagMat = std({ map: kraft, roughness: .95 });
  const makeBag = () => mesh(bagGeo, bagMat); const b1 = makeBag(); b1.position.set(-1.52, 1.12, -.5); b1.rotation.y = .35; b1.scale.setScalar(.8); scene.add(b1); const b2 = makeBag(); b2.position.set(-1.88, 1.12, -.62); b2.rotation.y = -.2; b2.scale.setScalar(.72); scene.add(b2);

  // coins, confetti and juice: one pool
  const bits = new T.InstancedMesh(new T.PlaneGeometry(.07, .1), new T.MeshStandardMaterial({ side: T.DoubleSide, roughness: .5 }), 150), pool = [], ob = new T.Object3D(); bits.frustumCulled = false; bits.count = 0; scene.add(bits);
  const burst = (p, n, colors, power = 3, size = 1, up = 2.4) => { for (let i = 0; i < n && pool.length < 150; i++) pool.push({ p: p.clone(), v: new T.Vector3((Math.random() - .5) * power, up + Math.random() * power * .7, (Math.random() - .5) * power + .6), r: Math.random() * 9, s: size * (.7 + Math.random() * .7), l: 1.1 + Math.random() * .7, c: col(colors[i % colors.length]) }); };

  const mk = k => ({ ...k, sky: k.sky.map(col), sun: col(k.sun), fog: col(k.fog), pos: new T.Vector3(...k.pos) }), day = DAY.map(mk), now = mk(DAY[0]);
  let time = 0, tukAt = 6, target = 0;
  const light = f => {
    const i = Math.min(2, Math.floor(f)), t = f >= 3 ? 1 : f - i, a = day[i], b = day[i + 1], L = (o, k) => o[k] = mix(a[k], b[k], t);
    ['si', 'hemi', 'env', 'night', 'exp'].forEach(k => L(now, k)); now.sky.forEach((c, j) => c.lerpColors(a.sky[j], b.sky[j], t));
    sun.color.lerpColors(a.sun, b.sun, t); sun.intensity = now.si; sun.position.lerpVectors(a.pos, b.pos, t); hemi.intensity = now.hemi; scene.environmentIntensity = now.env; scene.fog.color.lerpColors(a.fog, b.fog, t);
    skyMat.uniforms.a.value.copy(now.sky[0]); skyMat.uniforms.b.value.copy(now.sky[1]); skyMat.uniforms.c.value.copy(now.sky[2]); skyMat.uniforms.n.value = now.night;
    lit.forEach(([m, max, min = 0]) => { m.emissiveIntensity = mix(min, max, smooth(.1, 1, now.night)); }); lamp.intensity = now.night * 26; awnMat.emissiveIntensity = mix(.5, .06, now.night); renderer.toneMappingExposure = now.exp;
  };
  let phase = 0; light(0);

  return {
    scene, camera, hit, crates, scale, pan, weigh, tea, cups, makeBag, burst, sun,
    setPhase(p, jump) { target = p; if (jump) { phase = p; light(p); } },
    unlock(k, on, jump) { const c = crates[k]; if (jump) { c.cover.visible = !on; c.cover.position.set(0, 0, 0); c.cover.rotation.set(0, 0, 0); c.heap.visible = on; c.tag.visible = on; c.fly = 0; } else if (on && c.cover.visible) { c.heap.visible = c.tag.visible = true; c.fly = .001; } },
    resize(w, h) {
      const a = w / h; camera.aspect = a; const tall = a < .8, D = 7.35;
      const half = tall ? 2.42 / a : Math.max(2.3 / a, 2.95); camera.fov = clamp(2 * Math.atan(half / D) * 180 / Math.PI, 30, 74);
      camera.position.set(0, tall ? 4.75 : 4.05, tall ? 6.35 : 6.7); camera.userData.look = new T.Vector3(0, tall ? mix(1.7, 2.42, clamp((.62 - a) / .17)) : 1.55, tall ? .1 : -.2); camera.lookAt(camera.userData.look); camera.updateProjectionMatrix();
    },
    update(dt) {
      time += dt; if (Math.abs(target - phase) > .002) { phase += clamp(target - phase, -dt * .12, dt * .12); light(phase); }
      skyMat.uniforms.t.value = steamMat.uniforms.t.value = time; palms.forEach((p, i) => { p.rotation.z = Math.sin(time * .8 + i * 2) * .012; });
      const w = val.geometry.attributes.position; if (!val.o) val.o = w.array.slice(); for (let i = 0; i < w.count; i++) w.setZ(i, Math.sin(time * 1.6 + val.o[i * 3] * 1.7) * .045 * -val.o[i * 3 + 1]); w.needsUpdate = true;
      if ((tukAt -= dt) < 0) { tuk.position.x = 13; tuk.rotation.y = Math.PI; tukAt = 17 + Math.random() * 14; } if (tuk.position.x > -14) { tuk.position.x -= dt * 4.2; tuk.position.y = Math.abs(Math.sin(time * 14)) * .02; }
      for (const c of crates) { if (c.dip > 0) c.dip = Math.max(0, c.dip - dt * 5); c.g.position.y = c.base.y - Math.sin(c.dip * Math.PI) * .05; if (c.fly) { c.fly += dt * 1.6; c.cover.position.set(0, c.fly * 1.6, -c.fly * 1.2); c.cover.rotation.set(c.fly * 1.7, c.fly, .4 * c.fly); if (c.fly > 1.4) { c.fly = 0; c.cover.visible = false; } } }
      for (let i = pool.length - 1; i >= 0; i--) { const b = pool[i]; b.l -= dt; if (b.l <= 0) { pool.splice(i, 1); continue; } b.v.y -= dt * 7; b.v.multiplyScalar(1 - dt * .7); b.p.addScaledVector(b.v, dt); b.r += dt * 9; }
      bits.count = pool.length; pool.forEach((b, i) => { ob.position.copy(b.p); ob.rotation.set(b.r, b.r * 1.3, b.r * .6); ob.scale.setScalar(b.s * Math.min(1, b.l * 2)); ob.updateMatrix(); bits.setMatrixAt(i, ob.matrix); bits.setColorAt(i, b.c); }); bits.instanceMatrix.needsUpdate = true; if (bits.instanceColor) bits.instanceColor.needsUpdate = true;
    },
  };
}
