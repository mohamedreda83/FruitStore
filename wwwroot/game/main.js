import { T, clamp, mix, smooth } from './kit.js';
import { makeFruits, NAMES } from './fruit.js';
import { makePerson } from './people.js';
import { makeEnvironment, makeWorld } from './world.js';
import { createShopGame } from './shopgame.js';
import { Sim, TICKS, UNDO, TEA, SERVE } from './sim.js';
import * as snd from './sound.js';
import { net, store, refresh, board, challenges, keep, flush, makeChallenge } from './net.js';

const $ = id => document.getElementById(id), fmt = n => Number(n).toLocaleString('en-US'), SEAT_X = [1.42, 0, -1.42], V = new T.Vector3();
const HEART = '<svg viewBox="0 0 24 24"><path d="M12 21C5 15.500 2 12 2 8a5 5 0 0 1 10-1.600A5 5 0 0 1 22 8c0 4-3 7.500-10 13z"/></svg>';
const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const code = new URLSearchParams(location.search).get('c');
let renderer, world, fruits, environment, shop, view = 'shop', boardMode = 1, sim = null, mode = 'home', run = null, acc = 0, last = 0, slots = [null, null, null], leaving = [], pool = [], bag = [], flying = [], tweens = [], shake = 0, panDip = 0, shownScore = 0, lesson = -1, dance = [], finished = null, size = [1, 1];

const tween = (d, fn, end) => tweens.push({ t: 0, d, fn, end });
let toastT; const toast = m => { $('toast').textContent = m; $('toast').classList.add('on'); clearTimeout(toastT); toastT = setTimeout(() => $('toast').classList.remove('on'), 2800); };
const buzz = p => { if (!snd.isMuted() && navigator.vibrate) try { navigator.vibrate(p); } catch { } };
const show = id => { document.querySelectorAll('.screen.on').forEach(s => { if (s.id !== 'load') s.classList.remove('on'); }); if (id) $(id).classList.add('on'); };
const project = (v) => { V.copy(v).project(world.camera); return [(V.x + 1) / 2 * size[0], (1 - V.y) / 2 * size[1]]; };

/* ── start ── */
const breathe = () => new Promise(r => setTimeout(r));
async function start() {
  const bar = (p) => { $('loadBar').style.width = p + '%'; return breathe(); };
  try { renderer = new T.WebGLRenderer({ canvas: $('view'), antialias: true, powerPreference: 'high-performance' }); }
  catch { $('loadText').textContent = 'جهازك مش قادر يشغّل اللعبة. جرّب تحدّث المتصفح أو افتحها من موبايل تاني.'; return; }
  renderer.debug.checkShaderErrors = false; renderer.shadowMap.enabled = true; renderer.shadowMap.type = T.PCFSoftShadowMap; renderer.toneMapping = T.ACESFilmicToneMapping; renderer.outputColorSpace = T.SRGBColorSpace;
  await bar(12);
  await Promise.race([Promise.all([document.fonts.load("800 40px 'Baloo Bhaijaan 2'", 'مانجو'), document.fonts.load("800 40px 'Baloo Bhaijaan 2'", '12')]), new Promise(r => setTimeout(r, 2500))]);
  fruits = makeFruits(); await bar(35);
  environment = makeEnvironment(renderer); shop = createShopGame({ renderer, fruits, environment, ended: shopEnded }); await bar(58); await shop.warm(p => bar(60 + p * 34));
  quality(store.read('g.q', 0)); resize(); addEventListener('resize', resize);
  welcome(); await bar(100);
  requestAnimationFrame(frame);
  setTimeout(() => { $('load').classList.add('gone'); setTimeout(() => { $('load').classList.remove('on'); document.body.classList.remove('loading'); }, 500); }, 150);
  sync();
}
function resize() { const w = innerWidth, h = innerHeight; size = [w, h]; renderer.setSize(w, h, false); shop.resize(w, h); world?.resize(w, h); }
/** The quick game's street is only built when someone plays it. */
async function street() {
  if (world) return; show('wait'); await breathe(); await breathe(); world = makeWorld(renderer, fruits, environment); world.resize(...size); if (q >= 3) world.sun.castShadow = false;
  for (let k = 0; k < 8; k++) { const p = makePerson(k); p.root.visible = false; world.scene.add(p.root); pool.push(p); if (k % 2) await breathe(); }
}
let q = 0; function quality(n) { q = n; renderer.setPixelRatio(Math.min(devicePixelRatio || 1, [2, 1.5, 1.15, .85, .66][n])); if (n >= 3 && world) world.sun.castShadow = false; renderer.setSize(innerWidth, innerHeight, false); }

/* ── the shop's side ── */
async function sync() {
  try { await refresh(code); } catch { }
  paintHome();
  if (net.state.challenge && !finished) { openChallenge(net.state.challenge); }
  const sent = await flush().catch(() => new Map()); if (finished && sent.has(finished.id)) paintResult(sent.get(finished.id)); else if (sent.size && mode === 'home') { try { await refresh(code); } catch { } paintHome(); }
  // A guest asked to share a round, went to sign in, and is back.
  const wish = store.read('g.share', null); if (wish && net.state.me && mode === 'home') { store.write('g.share', null); try { const c = await makeChallenge(wish); await refresh(c.code); if (net.state.challenge) { openChallenge(net.state.challenge); toast('التحدّي جاهز. ابعته لصاحبك.'); } } catch { } }
}
addEventListener('online', sync);
function paintHome() {
  const s = net.state, can = s.open !== false && (s.publicPlay !== false || s.friendsPlay !== false) && (s.shop !== false || s.quick !== false);
  if (mode === 'home') show(can ? ($('friend').classList.contains('on') ? 'friend' : $('board').classList.contains('on') ? 'board' : 'home') : 'closed');
  if (s.closedText) $('closedText').textContent = s.closedText;
  const on = s.publicPlay !== false, week = shop.saved(); $('playShop').hidden = !on || s.shop === false; $('play').hidden = !on || s.quick === false; $('newWeek').hidden = $('playShop').hidden || !week; $('friendQuick').disabled = s.quick === false;
  $('shopLine').textContent = week ? `كمّل أسبوعك، يوم ${week.day + 1} من 7، في الدرج ${fmt(week.cash)} ج` : 'اشتري، سعّر، رصّ، وحاسب أسبوع كامل'; $('boardModes').hidden = s.shop === false || s.quick === false; if (s.shop === false) boardMode = 0; else if (s.quick === false) boardMode = 1;
  $('friends').hidden = s.friendsPlay === false; $('toBoard').hidden = $('overBoard').hidden = s.showBoard === false; $('share').hidden = s.friendsPlay === false;
  $('reward').hidden = !s.reward; $('reward').textContent = s.reward || '';
  const me = $('homeMe'), best = store.read('g.best', 0); me.textContent = '';
  if (s.me?.shopRank && s.showBoard !== false) me.textContent = `مركزك في إدارة المحل: ${fmt(s.me.shopRank)} بمكسب ${fmt(s.me.shopBest)} ج`;
  else if (s.me?.weekRank && s.showBoard !== false) me.textContent = `مركزك الأسبوع ده: ${fmt(s.me.weekRank)} بسكور ${fmt(s.me.weekBest)}`;
  else if (!s.me && net.online) { me.append(link(' سجّل دخول'), ' علشان تنافس على جوايز الأسبوع'); }
  else if (best) me.textContent = `أحسن سكور ليك: ${fmt(best)}`;
}
const link = text => { const a = el('a', '', text.trim()); a.href = '/Account/Login?returnUrl=' + encodeURIComponent('/game' + (code ? '?c=' + code : '')); return a; };
const row = (r, me, unit = '') => { const li = el('li', me ? 'me' : ''); li.append(el('span', 'medal' + (r.rank <= 3 ? ' m' + r.rank : ''), r.rank)); const n = el('span', '', r.name + (me ? ' (إنت)' : '')); if (r.note) n.append(el('small', '', r.note)); li.append(n, el('b', '', fmt(r.score) + unit)); return li; };
async function openBoard(scope) {
  const mode = boardMode; show('board'); document.querySelectorAll('#boardModes button').forEach(b => b.setAttribute('aria-selected', +b.dataset.mode === mode)); document.querySelectorAll('#boardScopes button').forEach(b => b.setAttribute('aria-selected', b.dataset.scope === scope));
  const rows = $('rows'), say = t => rows.replaceChildren(el('li', 'none', t)); $('mine').textContent = ''; $('prizes').textContent = '';
  $('boardModes').hidden = scope === 'winners' || net.state.shop === false || net.state.quick === false;
  if (scope === 'winners' || scope === 'week' && mode === (net.state.prizeMode || 0)) (net.state.prizes || []).forEach((p, i) => { if (!p) return; const d = el('div'); d.append(el('span', 'medal m' + (i + 1), i + 1), el('span', '', p)); $('prizes').append(d); });
  say('لحظة...');
  try {
    const d = await board(scope, mode); if (document.querySelector('#boardScopes [aria-selected=true]').dataset.scope !== scope || mode !== boardMode) return; const unit = (scope === 'winners' ? d.mode : mode) ? ' ج' : '';
    if (!d.rows.length) return say(scope === 'winners' ? 'أول فايزين هيتعلنوا آخر الأسبوع.' : 'لسه محدش لعب الأسبوع ده. المركز الأول مستنيك.');
    rows.replaceChildren(...d.rows.map(r => row(r, r.me, unit)));
    if (d.me && !d.rows.some(r => r.me)) { const o = el('ol', 'rows'); o.append(row(d.me, true, unit)); $('mine').append(o); }
  } catch (e) { say(e.status ? e.message : 'الترتيب محتاج نت. تقدر تلعب عادي والسكور هيتبعت أول ما النت يرجع.'); }
}
let current = null;
function openChallenge(c) {
  current = c; show('friend'); $('friendTitle').textContent = `تحدّي ${c.by}`;
  $('friendText').textContent = c.scores.length ? 'نفس الزباين بنفس الطلبات للكل. الأشطر يكسب.' : ''; if (c.mode) $('friendText').textContent = 'إدارة المحل: نفس السوق ونفس الزباين لأسبوع كامل. اللي يكسب أكتر هو الأول.'; $('friendRows').replaceChildren(...c.scores.map(r => row(r, r.me, c.mode ? ' ج' : ''))); $('friendQuick').hidden = true;
  $('friendPlay').hidden = false; $('friendPlay').textContent = 'العب التحدّي'; $('friendShare').hidden = false; $('friendList').textContent = '';
}
async function openFriends() {
  current = null; show('friend'); $('friendTitle').textContent = 'تحدّى صاحبك'; $('friendText').textContent = 'العب دور، وابعت الرابط لصاحبك. هيقابل نفس الزباين بنفس الطلبات.'; $('friendRows').textContent = ''; $('friendPlay').textContent = 'تحدّي إدارة المحل'; $('friendPlay').hidden = net.state.shop === false; $('friendQuick').hidden = net.state.quick === false; $('friendShare').hidden = true; $('friendList').textContent = '';
  if (!net.state.me) { if (net.online) { $('friendText').append(' محتاج '); $('friendText').append(link('تسجّل دخول'), ' علشان نعمل الرابط.'); } return; }
  try { const l = await challenges(); if (l.length && !current) { $('friendList').append(el('h3', '', 'تحدّياتك')); l.forEach(c => { const b = el('button'); b.type = 'button'; b.append(el('span', '', `تحدّي ${c.by}${c.mode ? ' (إدارة المحل)' : ''}`), el('span', '', c.scores[0] ? `الأول ${c.scores[0].name}: ${fmt(c.scores[0].score)}` : '')); b.onclick = () => openChallenge(c); $('friendList').append(b); }); } } catch { }
}
const whatsapp = (c, score) => { const text = `${c.mode && score ? `كسبت ${fmt(score)} جنيه في أسبوع في إدارة المحل، تقدر تكسب أكتر؟` : score ? `جبت ${fmt(score)} في الفكهاني الشاطر، تقدر تكسرها؟` : 'تحدّيتك في الفكهاني الشاطر، ورّيني شطارتك!'}\n${location.origin}/game?c=${c.code}`; const u = 'https://wa.me/?text=' + encodeURIComponent(text); if (!window.open(u, '_blank')) location.href = u; };

/* ── a round ── */
function person(k) { let i = pool.findIndex(p => p.look === k); if (i < 0) { const p = makePerson(k); world.scene.add(p.root); return p; } return pool.splice(i, 1)[0]; }
const release = p => { p.root.visible = false; if (p.bag) { p.root.remove(p.bag); p.bag = null; } p.vip(false); pool.push(p); };
function welcome() { mode = 'home'; clear(); view = 'shop'; shop.attract(); }
function clear() {
  tweens = []; if (!world) return;
  slots.forEach(s => { if (s) { s.bub.remove(); release(s.p); } }); leaving.forEach(l => release(l.p)); dance.forEach(release); bag.forEach(b => world.pan.remove(b)); flying.forEach(f => world.scene.remove(f.m));
  slots = [null, null, null]; leaving = []; dance = []; bag = []; flying = []; tweens = []; $('floaters').textContent = $('bubbles').textContent = $('banner').textContent = ''; $('finger').hidden = $('hint').hidden = true; $('hud').hidden = $('teaTag').hidden = true; world.weigh(0);
}
async function begin(seed, kind, challenge) {
  snd.wake(); snd.stopMusic(); shop.clear(); await street(); shop.shop.exit(); view = 'quick'; clear(); show(null); finished = null; run = { seed: seed ?? crypto.getRandomValues(new Uint32Array(1))[0], kind, challenge }; sim = new Sim(run.seed); mode = 'play'; acc = 0; shownScore = 0; lastLevel = 0;
  $('hud').hidden = $('teaTag').hidden = false; $('hearts').innerHTML = HEART.repeat(3); $('hearts').setAttribute('aria-label', '3 فرص'); $('score').textContent = '0'; $('combo').hidden = true; world.setPhase(0, true);
  for (let k = 0; k < 8; k++) world.unlock(k, k < 4, true);
  lesson = store.read('g.taught', false) ? -1 : 0; teaTag(); snd.setTempo(0); snd.stopMusic(); snd.startMusic(); say('افتح يا باب الرزق');
}
let lastLevel = 0;
const say = t => { $('banner').replaceChildren(el('b', '', t)); };
const float = (v, text, cls = '') => { const [x, y] = project(v), f = el('span', 'float ' + cls, text); f.style.transform = `translate(${x}px,${y}px) translate(-50%,-50%)`; $('floaters').append(f); setTimeout(() => f.remove(), 1000); };
const teaTag = () => { $('teaTag').firstElementChild.textContent = sim.tea; $('teaTag').classList.toggle('none', !sim.tea); $('teaTag').setAttribute('aria-label', `شاي للزباين، فاضل ${sim.tea}`); world.cups.forEach((c, i) => { c.visible = i < sim.tea; }); };

function bubble(c, i) {
  const b = el('button', 'bubble' + (c.vip ? ' vip' : '')), box = el('span', 'in'), items = []; b.type = 'button';
  c.want.forEach((n, f) => { if (!n) return; const it = el('span', 'it'), im = el('img'); im.src = `fruit-${f}.webp`; im.alt = NAMES[f]; im.draggable = false; it.append(im, el('b', '', n)); it.dataset.f = f; box.append(it); items.push([f, n, it]); });
  const time = el('span', 'time'), fill = el('i'); time.append(fill); b.append(box, time, el('span', 'go', 'سلّم')); b.addEventListener('pointerdown', e => { e.preventDefault(); tap(SERVE + i); }); b.addEventListener('keydown', e => { if (e.key === 'Enter') tap(SERVE + i); });
  $('bubbles').append(b); return { bub: b, items, fill };
}
function tap(codeNo) {
  if (mode !== 'play' || !sim) return; snd.wake();
  if (!sim.act(codeNo)) { if (codeNo >= SERVE && codeNo < UNDO && !sim.bag.length && sim.seats[codeNo - SERVE]) float(slots[codeNo - SERVE].p.root.position.clone().setY(2.2), 'جهّز الطلب الأول', 'bad'); else if (codeNo < 8 && codeNo >= sim.open) toast(`${NAMES[codeNo]} لسه ما وصلتش. كمّل وهتفتح.`); else if (codeNo < 8 && sim.bag.length >= 12) toast('الميزان مليان. دوس عليه علشان تشيل.'); return; }
  events(); marks();
}
const SPOT = i => { if (i === 0) return [0, .15, 0]; if (i < 7) { const a = i / 6 * Math.PI * 2; return [Math.cos(a) * .33, .17, Math.sin(a) * .24]; } if (i < 11) { const a = i / 4 * Math.PI * 2 + .5; return [Math.cos(a) * .19, .38, Math.sin(a) * .15]; } return [0, .56, 0]; };
const PAN = [.17, .2, .155, .16, .165, .185, .2, .155];
function toPan(f, n) {
  const m = new T.Mesh(fruits[f].geo, fruits[f].mat); m.castShadow = true; const from = world.crates[f].g.localToWorld(new T.Vector3(0, .55, 0)), to = new T.Vector3(...SPOT(n)), wto = world.pan.localToWorld(to.clone()), sc = PAN[f], spin = Math.random() * 6; m.position.copy(from); m.scale.setScalar(fruits[f].size); world.scene.add(m); world.crates[f].dip = 1;
  const fl = { m }; flying.push(fl); bag.push(m); m.userData.f = f;
  tween(.26, t => { m.position.lerpVectors(from, wto, t); m.position.y += Math.sin(t * Math.PI) * .75; m.rotation.set(spin + t * 5, t * 4, 0); m.scale.setScalar(mix(fruits[f].size, sc, t)); }, () => {
    flying.splice(flying.indexOf(fl), 1); if (m.userData.gone) { world.scene.remove(m); return; } world.scene.remove(m); world.pan.add(m); m.position.copy(to); m.rotation.set(f === 6 ? 1.4 : (Math.random() - .5) * .8, spin, f === 1 ? 1.4 : (Math.random() - .5) * .8); panDip = 1; world.weigh(bag.length); tween(.18, t => m.scale.set(sc * (1 + .13 * Math.sin(t * Math.PI)), sc * (1 - .16 * Math.sin(t * Math.PI)), sc * (1 + .13 * Math.sin(t * Math.PI)))); });
}
const seatV = (i, y) => new T.Vector3(SEAT_X[i], y, -1.95);
function events() {
  for (const e of sim.out.splice(0)) {
    if (e.e === 'enter') {
      const p = person(e.c.look), side = e.i === 0 ? 1 : e.i === 2 ? -1 : Math.random() > .5 ? 1 : -1; p.root.visible = true; p.mood = 1; p.vip(e.c.vip); p.root.position.set(side * 5.2, 0, -3.4);
      slots[e.i] = { p, c: e.c, side, ...bubble(e.c, e.i) }; slots[e.i].bub.style.visibility = 'hidden'; snd.play(e.c.vip ? 'vip' : 'enter');
    } else if (e.e === 'add') { toPan(e.f, sim.bag.length - 1); snd.play('add', sim.bag.length); buzz(9); }
    else if (e.e === 'undo') { const m = bag.pop(); snd.play('undo'); if (m) { m.userData.gone = true; if (m.parent === world.pan) { world.pan.attach(m); world.scene.attach(m); const a = m.position.clone(), b = world.crates[e.f].g.localToWorld(new T.Vector3(0, .4, 0)), s0 = m.scale.x; const fl = { m }; flying.push(fl); tween(.22, t => { m.position.lerpVectors(a, b, t); m.position.y += Math.sin(t * Math.PI) * .5; m.scale.setScalar(mix(s0, fruits[e.f].size * .8, t)); }, () => { world.scene.remove(m); flying.splice(flying.indexOf(fl), 1); }); } } world.weigh(bag.length); }
    else if (e.e === 'serve') served(e);
    else if (e.e === 'wrong') { const s = slots[e.i]; if (s) { s.p.no = .6; } snd.play('wrong'); buzz([30, 40, 30]); shake = .5; float(seatV(e.i, 2.5), 'مش طلبي!', 'bad'); }
    else if (e.e === 'leave') { const s = slots[e.i]; if (!s) continue; s.bub.remove(); slots[e.i] = null; leaving.push({ p: s.p, side: s.side, t: 0, pose: 'storm' }); snd.play('leave'); buzz(120); shake = .8; float(seatV(e.i, 2.6), 'زهقت!', 'bad'); const h = $('hearts'); [...h.children].forEach((x, i) => x.classList.toggle('off', i >= sim.lives)); h.setAttribute('aria-label', `${sim.lives} فرص`); h.classList.remove('hit'); void h.offsetWidth; h.classList.add('hit'); }
    else if (e.e === 'tea') { snd.play('tea'); buzz(20); slots.forEach((s, i) => { if (s) { s.p.hop = .5; float(seatV(i, 2.5), 'تسلم!', ''); } }); teaTag(); }
    else if (e.e === 'over') finish();
  }
  $('combo').hidden = sim.multiplier < 2; const text = `×${sim.multiplier}`; if ($('combo').textContent !== text) { $('combo').textContent = text; $('combo').style.animation = 'none'; void $('combo').offsetWidth; $('combo').style.animation = ''; }
}
const THANKS = ['تسلم إيدك!', 'الله ينوّر!', 'حلو أوي!', 'يا سلام!', 'ربنا يبارك!'];
function served(e) {
  const s = slots[e.i]; if (!s) return; s.bub.remove(); slots[e.i] = null; const b = world.makeBag(), from = world.pan.localToWorld(new T.Vector3(0, .05, 0)), to = new T.Vector3(SEAT_X[e.i], 1.36, -1.42), items = bag; bag = [];
  world.scene.add(b); b.scale.setScalar(.01); const fl = { m: b }; flying.push(fl); items.forEach(m => { m.userData.gone = true; });
  tween(.13, t => { b.position.copy(from); b.scale.set(1.25 * t, 1.25 * t, 1.25 * t); items.forEach(m => m.scale.multiplyScalar(.86)); }, () => { items.forEach(m => { world.pan.remove(m); world.scene.remove(m); }); world.weigh(bag.length);
    tween(.27, t => { b.position.lerpVectors(from, to, t); b.position.y += Math.sin(t * Math.PI) * .6; b.scale.setScalar(mix(1.25, .92, t)); b.rotation.y = t * Math.PI * 2; }, () => {
      flying.splice(flying.indexOf(fl), 1); world.scene.remove(b); s.p.root.add(b); s.p.bag = b; b.position.set(0, 1.18, .5); b.rotation.set(0, 0, 0); s.p.hop = .5; s.p.mood = 1; world.burst(new T.Vector3(SEAT_X[e.i], 2.1, -1.6), e.c.vip ? 34 : 16, e.c.vip ? ['#f2b632', '#ffe08a', '#d98f1f'] : ['#f2b632', '#e2683c', '#6fa04f', '#fff3d6'], 3);
      leaving.push({ p: s.p, side: e.i === 1 ? s.side : s.side, t: -.55, pose: 'bagwalk' }); }); });
  float(seatV(e.i, 2.75), '+' + fmt(e.gain), e.c.vip || sim.multiplier > 2 ? 'gold' : ''); if (sim.combo && sim.combo % 3 === 0 && sim.combo <= 12) say(`${THANKS[sim.combo / 3 % THANKS.length | 0]} ×${sim.multiplier}`);
  snd.play('serve', sim.combo); buzz(18); teaTag();
  if (e.up) { const l = sim.level; snd.setTempo(l); snd.play('level'); world.setPhase(Math.min(3, l / 3)); const n = sim.open; if (l % 2 === 0 && n <= 8 && n > 4 + (l - 2) / 2 && l <= 8) { world.unlock(n - 1, true); say(`وصلت ${NAMES[n - 1]}!`); } else say(['', 'الزباين كترت', '', 'وقت الزحمة', '', 'السوق ولّع', '', 'إيدك خفيفة', ''][l] || `مستوى ${l + 1}`); }
}
function marks() {
  const have = Array(8).fill(0); sim.bag.forEach(f => have[f]++);
  slots.forEach(s => { if (!s) return; let ok = sim.bag.length > 0; s.items.forEach(([f, n, it]) => { it.classList.toggle('ok', have[f] === n); it.classList.toggle('much', have[f] > n); }); have.forEach((n, f) => { if (n !== s.c.want[f]) ok = false; }); s.bub.classList.toggle('ready', ok); s.ready = ok; });
}
function teach() {
  const f = $('finger'), h = $('hint'); if (lesson < 0) { f.hidden = h.hidden = true; return; }
  const i = slots.findIndex(s => s && s.c.enter === 0), s = slots[i]; if (!s) { f.hidden = h.hidden = true; return; }
  const have = Array(8).fill(0); sim.bag.forEach(x => have[x]++); const over = have.some((n, k) => n > s.c.want[k]), miss = s.c.want.findIndex((n, k) => n > have[k]); let at, text;
  if (over) { at = world.pan.localToWorld(new T.Vector3(0, .2, 0)); text = 'زيادة عن الطلب، دوس على الميزان تشيل'; } else if (miss >= 0) { at = world.crates[miss].g.localToWorld(new T.Vector3(0, .45, .1)); text = `كل دوسة = كيلو ${NAMES[miss]}`; } else { at = seatV(i, 1.9); text = 'الطلب جاهز، دوس على الزبون'; }
  const [x, y] = project(at); f.hidden = h.hidden = false; f.style.transform = `translate(${x - 14}px,${y}px)`; if (h.textContent !== text) h.textContent = text; if (sim.served >= 2) { lesson = -1; store.write('g.taught', true); }
}
function finish() {
  mode = 'over'; snd.stopMusic(); $('finger').hidden = $('hint').hidden = $('teaTag').hidden = true; slots.forEach(s => s?.bub.remove());
  const best = store.read('g.best', 0), isBest = sim.score > best; if (isBest) store.write('g.best', sim.score);
  finished = { mode: 0, id: Date.now() + '-' + run.seed, seed: run.seed, log: sim.log, score: sim.score, challenge: run.challenge?.code, kind: run.kind };
  if (sim.score > 0 && (run.kind !== 'new')) keep(finished);
  setTimeout(() => { if (mode !== 'over') return; $('hud').hidden = true; show('over'); snd.play(isBest && best ? 'best' : 'over'); $('overTitle').textContent = isBest && best ? 'رقم قياسي جديد ليك!' : sim.served > 60 ? 'معلّم كبير!' : sim.served > 25 ? 'شاطر يا فكهاني' : 'المحل قفل على كده';
    $('overUnit').textContent = 'نقطة'; $('lCombo').textContent = 'أعلى سلسلة'; $('lBest').textContent = 'أحسن سكور ليك'; $('fServed').textContent = sim.served; $('fCombo').textContent = sim.bestCombo; $('fBest').textContent = fmt(Math.max(best, sim.score)); $('overNote').className = 'note'; $('overNote').textContent = ''; $('share').textContent = 'ابعت التحدّي واتساب'; const end = finished.score; tweens.push({ t: 0, d: .9, fn: t => { $('overScore').textContent = fmt(Math.round(end * (1 - (1 - t) ** 3))); } }); goods(); result(); }, 900);
}
/** A week of running the shop is over: the same end panel, counted in pounds. */
function shopEnded(r, s) {
  mode = 'over'; const best = store.read('g.shopBest', 0), isBest = r.score > best; if (isBest) store.write('g.shopBest', r.score);
  finished = { mode: 1, id: Date.now() + '-' + r.seed, seed: r.seed, log: r.log, score: r.score, challenge: r.challenge?.code, kind: r.kind }; run = { challenge: r.challenge, kind: r.kind, seed: r.seed }; if (r.score > 0 && r.kind !== 'new') keep(finished);
  setTimeout(() => {
    if (mode !== 'over') return; show('over'); snd.play(isBest && best ? 'best' : r.score ? 'level' : 'over'); $('overTitle').textContent = s.broke ? 'الدرج فضي والمحل قفل' : isBest && best ? 'أحسن أسبوع ليك!' : r.score > 3000 ? 'معلّم السوق كله' : r.score > 1400 ? 'أسبوع كسبان' : 'أول الطريق'; $('overUnit').textContent = 'جنيه';
    $('fServed').textContent = s.served; $('lCombo').textContent = 'التقييم'; $('fCombo').textContent = (s.rating / 20).toFixed(1); $('lBest').textContent = 'أحسن أسبوع ليك'; $('fBest').textContent = fmt(Math.max(best, r.score));
    $('overNote').className = 'note'; $('overNote').textContent = ''; $('share').textContent = 'ابعت التحدّي واتساب'; const end = r.score; tweens.push({ t: 0, d: .9, fn: t => { $('overScore').textContent = fmt(Math.round(end * (1 - (1 - t) ** 3))); } }); goods(); result();
  }, 700);
}
async function result() {
  const mine = finished, n = $('overNote'), s = net.state; if (!mine.score) { if (mine.mode) { n.className = 'note warn'; n.textContent = 'اشتري أقل، وراقب اللي بيبوظ، وخلّي الاستاندات مليانة.'; } return; }
  const waiting = () => { if (finished !== mine) return; n.className = 'note warn'; n.textContent = ''; if (!net.state.me && net.online) n.append(link('سجّل دخول'), mine.challenge ? ' علشان سكورك ينزل في التحدّي.' : ' والسكور ده يتحسب في ترتيب الأسبوع.'); else n.textContent = 'السكور محفوظ، وهيتبعت أول ما النت يرجع.'; };
  if (mine.kind === 'new') { n.textContent = 'دورك جاهز. ابعت الرابط لصاحبك وشوف هيعمل إيه.'; return; }
  if (!s.me) { if (!net.online) await refresh(code).catch(() => { }); if (!net.state.me) return waiting(); }
  const sent = await flush().catch(() => new Map()); if (finished !== mine) return; if (sent.has(mine.id)) paintResult(sent.get(mine.id)); else waiting();
}
function paintResult(r) {
  const n = $('overNote'); n.className = 'note'; if (r.error) { n.className = 'note warn'; n.textContent = r.error; return; }
  if (finished.challenge) { const w = r.scores?.[0]; n.textContent = w ? (w.me ? 'إنت الأول في التحدّي دلوقتي!' : `${w.name} لسه الأول بسكور ${fmt(w.score)}.`) : 'السكور اتسجّل في التحدّي.'; if (r.scores) run.challenge = { ...run.challenge, scores: r.scores }; return; }
  if (r.weekRank && net.state.showBoard !== false) { n.textContent = r.weekRank <= 3 ? `مركزك ${r.weekRank} الأسبوع ده! حافظ عليه لآخر الأسبوع.` : `مركزك ${fmt(r.weekRank)} الأسبوع ده${r.toNext ? `، فاضلك ${fmt(r.toNext)} ${finished.mode ? 'جنيه' : 'نقطة'} على اللي قبلك.` : '.'}`; net.state.me = { ...net.state.me, ...(finished.mode ? { shopRank: r.weekRank, shopBest: r.weekBest } : { weekRank: r.weekRank, weekBest: r.weekBest }) }; } else n.textContent = 'السكور اتسجّل.';
}
function goods() { const l = (net.state.products || []).slice(0, 3); $('shop').hidden = !l.length || !net.online; $('shopRow').replaceChildren(...l.map(p => { const a = el('a'); a.href = '/Products/Details/' + p.id; const i = el('img'); i.src = p.image || 'logo.svg'; i.alt = ''; i.loading = 'lazy'; a.append(i, p.name, el('b', '', `${p.price} ج / ${p.unit}`)); return a; })); }
async function share() {
  if (finished.challenge) return whatsapp({ code: finished.challenge, mode: finished.mode }, finished.score);
  if (finished.code) return whatsapp({ code: finished.code, mode: finished.mode }, finished.score);
  if (!net.state.me) { store.write('g.share', { mode: finished.mode, seed: finished.seed, log: finished.log, score: finished.score }); toast('سجّل دخول الأول علشان نعمل رابط التحدّي.'); $('overNote').className = 'note warn'; $('overNote').textContent = ''; $('overNote').append(link('سجّل دخول'), ' علشان تبعت التحدّي لصاحبك.'); return; }
  const b = $('share'); b.disabled = true; try { const c = await makeChallenge(finished); finished.code = c.code; whatsapp({ ...c, mode: finished.mode }, finished.score); } catch (e) { toast(e.message); } b.disabled = false;
}

/* ── every frame ── */
let slow = 0, frames = 0, since = 0;
function frame(now) {
  requestAnimationFrame(frame); let dt = Math.min(.1, (now - last) / 1000 || 0); last = now; if (document.hidden) return;
  frames++; since += dt; if (since > 2.5) { const fps = frames / since; if (fps < 33 && q < 4 && mode !== 'paused' && !document.body.classList.contains('loading')) { slow += fps < 24 ? 2 : 1; if (slow >= 2) { let n = q + 1; const at = k => Math.min(devicePixelRatio || 1, [2, 1.5, 1.15, .85, .66][k]); while (n < 4 && at(n) === at(q)) n++; quality(n); store.write('g.q', q); slow = 0; } } else slow = 0; frames = since = 0; }
  if (mode === 'play' && view === 'quick') { acc += dt * TICKS; let n = 0; while (acc >= 1 && n++ < 6 && mode === 'play') { acc--; sim.step(); if (sim.out.length) { events(); marks(); } } if (n >= 6) acc = 0; }
  for (let i = tweens.length - 1; i >= 0; i--) { const w = tweens[i]; w.t += dt; const t = clamp(w.t / w.d); w.fn(t); if (t >= 1) { tweens.splice(tweens.indexOf(w), 1); w.end?.(); } }
  if (view === 'shop') { shop.frame(dt, mode === 'paused'); return shop.render(); }
  if (mode === 'paused') return renderer.render(world.scene, world.camera);
  slots.forEach((s, i) => {
    if (!s) return; const { p, c } = s, e = clamp(c.enter / 30 - (c.enter ? acc / 30 : 0)), k = 1 - smooth(0, 1, e), f = c.left / c.max; p.root.position.set(mix(s.side * 5.2, SEAT_X[i], k), 0, mix(-3.4, -1.95, smooth(.35, 1, k))); p.root.rotation.y = mix(-s.side * 1.35, -SEAT_X[i] * .12, smooth(.55, 1, k)); p.update(dt, c.enter ? 'walk' : 'wait', s.ready ? 1 : f > .62 ? 1 : mix(-1, .7, f / .62));
    if (c.enter) return; V.copy(p.root.position).setY(3.12); const [x, y] = project(V.clone()), b = s.bub; b.style.visibility = ''; const w = s.w || (s.w = b.offsetWidth), hw = w / 2 + 4; if (!s.in) { s.in = true; tween(.25, t => { s.pop = 1 - (1 - t) ** 3 * Math.cos(t * 7); }); }
    const h = b.offsetHeight, top = 62; b.style.transform = `translate(${clamp(x, hw, size[0] - hw) - w / 2}px,${Math.max(top, y - h)}px) scale(${s.pop ?? 1})`; s.fill.style.transform = `scaleX(${clamp(f)})`; s.fill.style.background = f > .5 ? 'var(--good)' : f > .25 ? 'var(--gold)' : 'var(--bad)'; b.classList.toggle('late', f < .2);
  });
  for (let i = leaving.length - 1; i >= 0; i--) { const l = leaving[i], p = l.p; l.t += dt * (l.pose === 'storm' ? 1.15 : .85); const t = Math.max(0, l.t); if (l.x === undefined) l.x = p.root.position.x; p.root.position.set(l.x + l.side * t * t * 5.2 + l.side * t * 1.2, 0, -1.95 - Math.min(1.5, t * 2.4)); p.root.rotation.y = l.side * 1.4 * smooth(0, .35, t); p.update(dt, l.t < 0 ? 'bag' : l.pose, l.pose === 'storm' ? -1 : 1); if (Math.abs(p.root.position.x) > 6.5) { release(p); leaving.splice(i, 1); } }
  dance.forEach((p, i) => { p.update(dt, 'wait', 1); if (Math.random() < dt * .12) p.hop = .5; });
  if (sim) { if (shownScore !== sim.score) { shownScore = Math.min(sim.score, shownScore + Math.max(1, Math.ceil((sim.score - shownScore) * dt * 9))); $('score').textContent = fmt(shownScore); } const [x, y] = project(world.tea.position.clone().setY(1.08)); $('teaTag').style.transform = `translate(${x}px,${y}px) translate(-50%,0)`; if (mode === 'play') teach(); }
  panDip = Math.max(0, panDip - dt * 5); world.pan.position.y = .4 - Math.min(.05, bag.length * .004) - Math.sin(panDip * Math.PI) * .035;
  shake = Math.max(0, shake - dt * 2.4); const c = world.camera, L = c.userData.look, s = shake * shake * .09, b = now / 1000; const cx = c.position.x, cy = c.position.y; c.position.x += Math.sin(b * .35) * .05 + (Math.random() - .5) * s; c.position.y += Math.sin(b * .5) * .02 + (Math.random() - .5) * s; c.lookAt(L); world.update(dt); renderer.render(world.scene, c); c.position.x = cx; c.position.y = cy;
}

/* ── hands ── */
const ray = new T.Raycaster(), P = new T.Vector2();
$('view').addEventListener('pointerdown', e => {
  e.preventDefault(); if (mode !== 'play') return; if (view === 'shop') return shop.down(e); P.set(e.clientX / size[0] * 2 - 1, 1 - e.clientY / size[1] * 2); ray.setFromCamera(P, world.camera);
  const h = ray.intersectObjects(world.hit, false)[0]?.object.userData; let near = null;
  if (h?.crate != null) return tap(h.crate); if (h?.pan) return tap(UNDO); if (h?.tea) return tap(TEA);
  slots.forEach((s, i) => { if (!s || s.c.enter) return; const [x] = project(s.p.root.position), d = Math.abs(x - e.clientX); if (d < size[0] * .17 && (!near || d < near[1])) near = [i, d]; }); if (near && e.clientY < project(new T.Vector3(0, .7, -1.3))[1]) tap(SERVE + near[0]);
});
addEventListener('keydown', e => {
  if (e.repeat || e.ctrlKey || e.altKey || e.metaKey) return; if (e.key === 'Escape' && (mode === 'play' || mode === 'paused')) return mode === 'play' ? pause() : resume(); if (mode !== 'play') return;
  if (view === 'shop') return void shop.key(e, true);
  if (e.key >= '1' && e.key <= '8') tap(+e.key - 1); else if (e.key === 'Backspace') tap(UNDO); else if (e.key.toLowerCase() === 't') tap(TEA); else if (e.key === ' ' && e.target === document.body) { e.preventDefault(); const i = slots.findIndex(s => s?.ready); if (i >= 0) tap(SERVE + i); }
});
addEventListener('keyup', e => { if (view === 'shop') shop.key(e, false); });
/** Between days the morning panel is already a pause, so there is nothing to stop. */
function pause() { if (mode !== 'play') return; if (view === 'shop') { shop.save(); shop.rest(); if (!shop.playing) return; } mode = 'paused'; $('pauseNote').hidden = view !== 'shop'; snd.stopMusic(); show('paused'); }
function resume() { mode = 'play'; acc = 0; show(null); snd.wake(); snd.startMusic(); }
function openShop(fresh, seed, kind = 'solo', challenge) { snd.wake(); finished = sim = null; clear(); view = 'shop'; mode = 'play'; if (fresh || !shop.carryOn()) shop.begin(seed, kind, challenge); }
const again = () => { if (view !== 'shop') return begin(run.challenge ? run.seed : null, run.kind, run.challenge); const r = shop.run || run; openShop(true, r.challenge ? r.seed : null, r.kind, r.challenge); };
document.addEventListener('visibilitychange', () => { if (document.hidden) { pause(); snd.sleep(); } });
addEventListener('pagehide', () => snd.sleep());
const muteIcon = () => { const m = snd.isMuted(); for (const id of ['mute', 'mute2']) { $(id).innerHTML = `<svg viewBox="0 0 24 24"><path d="M4 9.500v5h3.500L12 19V5L7.500 9.500z"/>${m ? '<path d="m16 9.500 5 5m0-5-5 5"/>' : '<path d="M15.500 9a4 4 0 0 1 0 6M18 6.500a8 8 0 0 1 0 11"/>'}</svg>`; $(id).setAttribute('aria-label', m ? 'شغّل الصوت' : 'اقفل الصوت'); } };
const home = () => { $('toast').classList.remove('on'); if (shop.running) shop.drop(); finished = null; sim = null; snd.stopMusic(); welcome(); paintHome(); show('home'); paintHome(); };
const on = (id, fn) => $(id).addEventListener('click', () => { snd.wake(); snd.play('tap'); fn(); });
for (const id of ['mute', 'mute2']) $(id).addEventListener('click', () => { snd.setMuted(!snd.isMuted()); snd.wake(); muteIcon(); });
on('play', () => begin(null, 'solo')); on('playShop', () => openShop(false)); on('newWeek', () => openShop(true)); on('pause', pause); on('pause2', pause); on('planQuit', home); on('resume', resume); on('restart', again); on('quit', home); on('overHome', home); on('again', again); on('share', share); on('toBoard', () => openBoard('week')); on('overBoard', () => { boardMode = finished?.mode ?? boardMode; openBoard('week'); }); on('friends', openFriends);
on('friendPlay', () => current ? (current.mode ? openShop(true, current.seed, 'challenge', current) : begin(current.seed, 'challenge', current)) : openShop(true, null, 'new')); on('friendQuick', () => begin(null, 'new')); on('friendShare', () => whatsapp(current)); $('teaTag').addEventListener('pointerdown', e => { e.preventDefault(); tap(TEA); });
document.querySelectorAll('#boardScopes button').forEach(b => b.addEventListener('click', () => openBoard(b.dataset.scope))); document.querySelectorAll('#boardModes button').forEach(b => b.addEventListener('click', () => { boardMode = +b.dataset.mode; openBoard(document.querySelector('#boardScopes [aria-selected=true]').dataset.scope); })); document.querySelectorAll('[data-close]').forEach(b => b.addEventListener('click', () => show(finished ? 'over' : 'home')));
// The app's back button: close what is open first; false means leave the game.
window.gameBack = () => { if (mode === 'play') { if (view === 'shop' && !shop.playing) home(); else pause(); return true; } if (mode === 'paused') { home(); return true; } if (document.querySelector('.screen.on:not(#home):not(#load):not(#closed)')) { home(); return true; } return false; };
addEventListener('contextmenu', e => e.preventDefault()); muteIcon(); start();
