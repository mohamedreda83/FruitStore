// Running the shop for a week: the controls, the panels and the people on top of shop.js (what you see) and shopsim.js (the rules).
import { T, clamp, mix } from './kit.js';
import { NAMES } from './fruit.js';
import { makePerson } from './people.js';
import { makeShop } from './shop.js';
import { ShopSim, resume, TICKS, DAY, DAYS, FRUITS, STOP, ACT, PAY, BUY, RETURN, UP, DOWN, UPGRADE, OPEN, COST, FAIR, SPOIL, PRICES, LEVELS, HELPER, HEAT, MATCH, RAIN, WEDDING, COLD, FRIDAY, STAND_X, STAND_Z, SPOT_X, SPILLS, BIKE } from './shopsim.js';
import * as snd from './sound.js';
import { store } from './net.js';

const $ = id => document.getElementById(id), fmt = n => Number(n).toLocaleString('en-US'), M = v => v / 1000, SIZE = .6;
const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
const svg = d => { const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg'); s.setAttribute('viewBox', '0 0 24 24'); const p = document.createElementNS('http://www.w3.org/2000/svg', 'path'); p.setAttribute('d', d); s.append(p); return s; };
const pic = f => { const i = el('img'); i.src = `fruit-${f}.webp`; i.alt = NAMES[f]; i.draggable = false; return i; };
const DAY_NAMES = ['السبت', 'الأحد', 'الاتنين', 'التلات', 'الأربع', 'الخميس', 'الجمعة'];
const EVENTS = {
  0: ['يوم عادي', 'مفيش جديد في السوق النهارده.'], [HEAT]: ['حر نار', 'البطيخ والعنب هيتخطفوا، بس الفاكهة بتبوظ أسرع.'], [MATCH]: ['ماتش القمة بالليل', 'زحمة في آخر اليوم، والطلب على البرتقال والموز.'],
  [RAIN]: ['مطرة', 'الشارع هادي. ما تشتريش كتير.'], [WEDDING]: ['فرح في الشارع', 'المانجو والتفاح مطلوبين، والناس بتاخد كميات.'], [COLD]: ['دور برد ماشي', 'الكل عايز برتقال وجوافة.'], [FRIDAY]: ['زحمة الجمعة', 'أكبر يوم في الأسبوع وآخر يوم. اللي يفضل عندك مش هيتحسب.'],
};
const UPS = [['عربية نقل', 'تشيل قفصين في المشوار الواحد'], ['تلاجة', 'التالف ينزل للنص'], ['كاشير مساعد', `يحاسب وانت بترصّ، ويوميته 80 ج`], ['نور ولافتة', 'زباين أكتر كل يوم'], ['أرفف أكبر', 'الاستاند يشيل 30 كيلو بدل 20'], ['جزمة مريحة', 'تتحرك أسرع']];
const DO = { take: 'شيل القفص', fill: 'رصّ', put: 'رجّع القفص', clean: 'نضّف', answer: 'ردّ على التليفون', pack: 'عبّي للطلب', deliver: 'سلّم الطلب' };
const UPGRADE_ICON = ['M3 6h11v9H3zM14 9h4l3 3v3h-7zM7 18a1.800 1.800 0 1 0 0-.1M17 18a1.800 1.800 0 1 0 0-.1', 'M6 3h12v18H6zM6 10h12M9 6v2M9 13v3', 'M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21c0-5 4-7 8-7s8 2 8 7', 'M9 18h6M10 21h4M12 3a6 6 0 0 0-4 10c1 1 1 2 1 2h6s0-1 1-2a6 6 0 0 0-4-10z', 'M4 4v17M20 4v17M4 8h16M4 14h16M4 20h16', 'M3 17v-6l5 1 3 3c3 1 9 0 10 4H3z'];

export function createShopGame({ renderer, fruits, environment, ended }) {
  const shop = makeShop(renderer, fruits, environment), pool = [], V = new T.Vector3(); let size = [1, 1];
  let sim = null, run = null, acc = 0, actors = new Map(), me = null, helper = null, rider = null, extras = [], crate = null, crateOf = '', stick = null, keys = new Set(), wantDir = STOP, sent = -9, tab = 'buy', shownCash = 0, bubbles = new Map(), dealFor = null, clockText = '', saveAt = 0, lesson = false, filled = 0, demo = 0, lastAct = '';
  const project = (x, y, z) => { V.set(x, y, z).project(shop.camera); return [(V.x + 1) / 2 * size[0], (1 - V.y) / 2 * size[1]]; };
  const float = (x, y, z, text, cls = '') => { const [a, b] = project(x, y, z), f = el('span', 'float small ' + cls, text); f.style.transform = `translate(${clamp(a, 60, size[0] - 60)}px,${Math.max(110, b)}px) translate(-50%,-50%)`; $('floaters').append(f); setTimeout(() => f.remove(), 1300); };
  const buzz = p => { if (!snd.isMuted() && navigator.vibrate) try { navigator.vibrate(p); } catch { } };
  let toastT; const toast = m => { $('toast').textContent = m; $('toast').classList.add('on'); clearTimeout(toastT); toastT = setTimeout(() => $('toast').classList.remove('on'), 3000); };

  /* ── people ── */
  function make(look) { const p = makePerson(look, true); p.root.scale.setScalar(SIZE); p.root.traverse(m => { m.castShadow = false; }); const b = shop.blob(); b.position.y = .03; p.root.add(b); p.root.visible = false; shop.scene.add(p.root); return p; }
  const take = look => { let i = pool.findIndex(p => p.look === look); if (i < 0) i = pool.findIndex(p => p.look < 8); return i < 0 ? make(look) : pool.splice(i, 1)[0]; };
  const give = p => { p.root.visible = false; if (p.bag) { p.root.remove(p.bag); p.bag = null; } p.hop = p.no = 0; pool.push(p); };
  const face = (p, a, dt) => { let d = (a - p.root.rotation.y) % (Math.PI * 2); if (d > Math.PI) d -= Math.PI * 2; if (d < -Math.PI) d += Math.PI * 2; p.root.rotation.y += d * Math.min(1, dt * 11); };
  async function warm(step) { for (let k = 0; k < 9; k++) { const p = make(k); if (k === 8) me = p; else pool.push(p); if (k % 2) await step(k / 9); } }
  function clear() {
    actors.forEach(a => give(a.p)); actors.clear(); extras.forEach(give); extras = []; bubbles.forEach(b => b.remove()); bubbles.clear(); hold(-1); shop.pin(null); shop.spill(-1); shop.ring(false); if (rider) rider.root.visible = false; if (helper) helper.root.visible = false;
    for (const id of ['shopHud', 'act', 'deal', 'order', 'stick', 'labels']) $(id).hidden = true; $('labels').textContent = $('floaters').textContent = $('bubbles').textContent = ''; $('hint').hidden = true; dealFor = null; stick = null; keys.clear(); wantDir = STOP;
  }
  const carryBag = p => { const b = shop.makeBag(); b.position.set(0, 1.05, .5); b.scale.setScalar(.95); p.root.add(b); p.bag = b; };
  const callRider = () => { if (!rider) rider = make(10); rider.root.visible = true; rider.root.position.set(M(BIKE[0]) + .95, 0, M(BIKE[1]) + .35); rider.root.rotation.y = Math.PI * .85; };
  function hold(f, kg = 0) { const key = f < 0 ? '' : f + ':' + (kg > 10 ? 2 : 1); if (key === crateOf) { return; } crateOf = key; if (crate) { me.root.remove(crate); crate = null; } if (f < 0) return; crate = new T.Group(); for (let i = 0; i < (kg > 10 ? 2 : 1); i++) { const c = shop.makeCrate(f); c.position.y = i * .34; crate.add(c); } crate.scale.setScalar(.95); crate.position.set(0, 1.05, .72); me.root.add(crate); }

  /* ── the shop behind the menu ── */
  function attract() {
    sim = null; run = null; clear(); shop.enter(); shop.light(.55); shop.hands(17.2);
    shop.goods({ open: FRUITS, cap: 20, stand: [20, 18, 20, 17, 20, 19, 20, 18], store: [40, 30, 50, 40, 20, 30, 60, 30], level: Array(FRUITS).fill(1) }, f => FAIR[f]);
    me.root.visible = true; me.root.position.set(3.35, 0, 2.2); me.root.rotation.y = -Math.PI / 2;
    for (const [k, x, z, r] of [[1, 1.5, 2.3, 1.5], [3, -1.35, 2.3, 1.4], [2, .5, 1.05, 2.8], [6, -2.1, .3, -1.6], [7, 1.7, -.2, 1.3]]) { const p = take(k); p.root.visible = true; p.root.position.set(x, 0, z); p.root.rotation.y = r; extras.push(p); }
  }

  /* ── a week ── */
  function begin(seed, kind, challenge) { run = { seed: seed ?? crypto.getRandomValues(new Uint32Array(1))[0], kind, challenge }; sim = new ShopSim(run.seed); open(); }
  function carryOn() { const s = saved(); if (!s) return false; const r = resume(s.seed, s.log, s.t); if (!r || r.over) { store.write('g.week', null); return false; } run = { seed: s.seed, kind: s.kind, challenge: s.challenge }; sim = r; open(); return true; }
  const saved = () => { const s = store.read('g.week', null); return s && Array.isArray(s.log) ? s : null; };
  const save = () => { if (sim && !sim.over && sim.log.length) store.write('g.week', { seed: run.seed, kind: run.kind, challenge: run.challenge, log: sim.log, t: sim.t, day: sim.day, cash: sim.cash }); };
  function open() {
    clear(); shop.enter(); acc = 0; shownCash = sim.cash; filled = 0; lesson = !store.read('g.shopTaught', false); me.root.visible = true; me.x = me.px = sim.x; me.z = me.pz = sim.z; me.root.rotation.y = 0; hud(); shop.goods(sim, f => sim.price(f)); shop.follow(M(sim.x), M(sim.z), 0);
    if (sim.phase === 'plan') return planning();
    // back in the middle of a day: everyone is where they were
    for (const c of sim.people) { const p = take(c.look), a = { p, c, x: c.x, z: c.z, px: c.x, pz: c.z, mood: 1 }; p.root.visible = true; p.root.position.set(M(c.x), 0, M(c.z)); p.root.rotation.y = c.s === 2 ? Math.PI / 2 : 0; if (c.paid) carryBag(p); actors.set(c.id, a); }
    hold(sim.hand, sim.kg); shop.spill(sim.spill); if (sim.order) { if (sim.order.on) callRider(); else shop.ring(true); } play();
  }
  function play() {
    document.querySelectorAll('.screen.on').forEach(s => s.classList.remove('on')); $('shopHud').hidden = $('act').hidden = $('labels').hidden = false; stick = null; wantDir = sim.dir; acc = 0; lastAct = null;
    $('labels').replaceChildren(...Array.from({ length: FRUITS }, () => { const b = el('span', 'kg'); b.hidden = true; return b; })); snd.setTempo(0); snd.stopMusic(); snd.startMusic(); hud();
    helper ??= null; if (sim.has[HELPER]) { helper ??= make(9); helper.root.visible = true; helper.root.position.set(3.25, 0, 2.75); helper.root.rotation.y = -Math.PI / 2; }
  }
  const say = t => { $('banner').replaceChildren(el('b', '', t)); };

  /* ── morning: what to buy, at what price, what to improve ── */
  const seg = () => document.querySelectorAll('#plan .seg button').forEach(b => b.setAttribute('aria-selected', b.dataset.tab === tab));
  function planning(first = true) {
    $('shopHud').hidden = $('act').hidden = $('deal').hidden = $('order').hidden = $('labels').hidden = $('stick').hidden = $('hint').hidden = true; snd.stopMusic(); save();
    document.querySelectorAll('.screen.on').forEach(s => s.classList.remove('on')); if (first && sim.day > 0) return report(); tab = 'buy'; $('plan').classList.add('on'); paintPlan(); $('planList').scrollTop = 0;
  }
  function doPlan(code) { if (!sim.act(code)) { toast(code >= UPGRADE ? 'الفلوس مش مكفّية.' : code < RETURN ? (sim.store[code - BUY] + 10 > 60 ? 'المخزن مليان من النوع ده.' : 'الفلوس مش مكفّية.') : ''); return; } snd.play(code < UP ? 'add' : 'tap', 3); buzz(8); paintPlan(); }
  const btn = (text, label, code, off) => { const b = el('button', 'step', text); b.type = 'button'; b.setAttribute('aria-label', label); b.disabled = off; b.onclick = () => doPlan(code); return b; };
  function paintPlan() {
    const [t, d] = EVENTS[sim.event]; $('planDay').textContent = `${DAY_NAMES[sim.day]}، يوم ${sim.day + 1} من ${DAYS}`; $('planCash').textContent = fmt(sim.cash) + ' ج'; $('newsT').textContent = t; $('newsD').textContent = d; seg(); $('suggest').hidden = tab !== 'buy'; $('planTip').hidden = !(lesson && tab === 'buy');
    const list = $('planList'), at = list.scrollTop, rows = [];
    if (tab === 'buy') for (let f = 0; f < FRUITS; f++) {
      const r = el('div', 'good'); r.append(pic(f)); const mid = el('div', 'what'); r.append(mid);
      if (f >= sim.open) { r.classList.add('later'); mid.append(el('b', '', NAMES[f]), el('small', '', `هتوصل يوم ${DAY_NAMES[f - 3]}`)); rows.push(r); continue; }
      const m = sim.market[f], c = sim.cost(f), have = sim.stand[f] + sim.store[f]; const nm = el('b', '', NAMES[f]); if (sim.favoured(f)) nm.append(el('i', 'hot', 'مطلوب')); else if (SPOIL[f] >= 35) nm.append(el('i', 'soft', 'بيبوظ بسرعة'));
      const cost = el('small', m <= 92 ? 'good-buy' : m >= 113 ? 'bad-buy' : '', `القفص ${fmt(c * 10)} ج${m <= 92 ? ' (رخيص)' : m >= 113 ? ' (غالي)' : ''}`); mid.append(nm, cost, el('small', '', `عندك ${have} كيلو`));
      const buy = el('div', 'stepper'), n = el('span', 'n', sim.bought[f]); n.setAttribute('aria-label', 'أقفاص النهارده'); buy.append(btn('+', `زوّد قفص ${NAMES[f]}`, BUY + f, sim.cash < c * 10 || sim.store[f] + 10 > 60), n, btn('−', `شيل قفص ${NAMES[f]}`, RETURN + f, !sim.bought[f]));
      const lv = sim.level[f], pr = el('div', 'stepper price' + (lv > 2 ? ' high' : lv < 1 ? ' low' : '')), pv = el('span', 'n'); pv.append(el('b', '', sim.price(f) + ' ج'), el('small', '', ['عرض', 'سعر السوق', 'أعلى شوية', 'غالي', 'نار'][lv])); pr.append(btn('+', `علّي سعر ${NAMES[f]}`, UP + f, lv >= LEVELS.length - 1), pv, btn('−', `نزّل سعر ${NAMES[f]}`, DOWN + f, !lv));
      const cols = el('div', 'cols'); const a = el('div'); a.append(el('span', 'lab', 'أقفاص'), buy); const b = el('div'); b.append(el('span', 'lab', 'سعر الكيلو'), pr); cols.append(a, b); r.append(cols); rows.push(r);
    } else UPS.forEach(([name, what], i) => { const r = el('div', 'good up' + (sim.has[i] ? ' has' : '')); const ic = el('span', 'ic'); ic.append(svg(UPGRADE_ICON[i])); const mid = el('div', 'what'); mid.append(el('b', '', name), el('small', '', what)); r.append(ic, mid); if (sim.has[i]) r.append(el('span', 'own', 'عندك')); else { const b = el('button', 'buyup', fmt(PRICES[i]) + ' ج'); b.type = 'button'; b.disabled = sim.cash < PRICES[i]; b.onclick = () => doPlan(UPGRADE + i); r.append(b); } rows.push(r); });
    list.replaceChildren(...rows); list.scrollTop = at; shop.goods(sim, f => sim.price(f));
  }
  /** A sensible morning's shopping for someone who doesn't want to think about it. */
  function suggest() {
    let n = 0; const target = f => Math.round((22 + sim.day * 3) * (sim.favoured(f) ? 1.8 : 1) * (sim.event === RAIN ? .7 : 1) * (SPOIL[f] > 30 ? .8 : 1) * (sim.market[f] > 115 ? .8 : 1) / 10) * 10;
    for (let k = 0; k < 6; k++) for (let f = 0; f < sim.open; f++) if (sim.stand[f] + sim.store[f] < target(f) && sim.cash - sim.cost(f) * 10 >= 250 && sim.act(BUY + f)) n++;
    if (n) { snd.play('add', 5); paintPlan(); } else toast(sim.cash < 300 ? 'الفلوس على القد. بيع اللي عندك الأول.' : 'عندك اللي يكفّي النهارده.');
  }
  function openDoors() { if (sim.stand.every((n, f) => !n && !sim.store[f])) return toast('اشتري بضاعة الأول.'); snd.wake(); sim.act(OPEN); sim.out.length = 0; me.px = me.x = sim.x; me.pz = me.z = sim.z; shop.goods(sim, f => sim.price(f)); play(); say('افتح يا باب الرزق'); snd.play('level'); }
  const line = (list, name, n, cls = '') => { if (!n && cls !== 'sum') return; const d = el('div', cls || (n < 0 ? 'minus' : '')); d.append(el('span', '', name), el('b', '', `${n < 0 ? '−' : ''}${fmt(Math.abs(n))} ج`)); list.append(d); };
  function bill(list, d) { list.textContent = ''; line(list, 'المبيعات', d.sales); line(list, 'بقشيش', d.tips); line(list, 'بضاعة', -d.goods); line(list, 'إيجار ونور', -d.rent); line(list, 'يومية المساعد', -d.wage); line(list, 'تطوير المحل', -d.invested); line(list, 'زاد أو نقص في الدرج', d.end - d.cash - d.sales - d.tips + d.goods + d.rent + d.wage + d.invested); line(list, 'الفرق عن امبارح', d.end - d.cash, 'sum'); }
  function report() {
    const d = sim.days[sim.days.length - 1]; $('dayTitle').textContent = `قفلنا يوم ${DAY_NAMES[sim.day - 1]}`; bill($('bill'), d); $('dayCash').textContent = fmt(sim.cash) + ' ج'; $('dayFacts').replaceChildren(...[['زباين حاسبت', d.served], ['التقييم', (sim.rating / 20).toFixed(1)], ['تالف', d.kg + ' كيلو']].map(([a, b]) => { const x = el('div'); x.append(el('dt', '', a), el('dd', '', b)); return x; }));
    const t = d.empty >= 6 ? 'زباين كتير ملقتش طلبها على الاستاند. رصّ قبل ما يخلص.' : d.dear >= 6 ? 'ناس كتير شافت الأسعار غالية. نزّل درجة.' : d.slow >= 2 ? 'في زباين زهقت من الطابور. قرّب من الكاشير أكتر.' : d.kg >= 12 ? 'التالف كتير. اشتري أقل من اللي بيبوظ بسرعة، أو هات تلاجة.' : 'يوم نضيف. كمّل كده.'; $('dayTip').textContent = t; $('dayEnd').classList.add('on'); snd.play(d.end > d.cash ? 'level' : 'over');
  }

  /* ── at the counter ── */
  function dealSheet() {
    const c = sim.queue[0], d = c?.deal, on = !!d && sim.atCounter && sim.phase === 'open'; $('deal').hidden = !on; if (!on) { dealFor = null; return; } if (dealFor === c) return; dealFor = c;
    const goods = $('dealGoods'); goods.replaceChildren(...c.got.flatMap((n, f) => { if (!n) return []; const s = el('span'); s.append(pic(f), el('b', '', n)); return [s]; }), el('strong', '', fmt(d.total) + ' ج'));
    $('dealText').textContent = d.k === 0 ? (d.wallet ? 'حوّلهالك على المحفظة.' : 'اداك المبلغ بالظبط.') : d.k === 1 ? `اداك ${fmt(d.note)} ج. الباقي كام؟` : `«خليهم ${fmt(d.offer)} ج وأبقى زبونك»`;
    const list = d.k === 0 ? ['تمام، استلمت'] : d.k === 1 ? d.list.map(n => fmt(n) + ' ج') : [`ماشي، ${fmt(d.offer)}`, `نقسمها، ${fmt(d.half)}`, 'السعر واحد']; $('dealButtons').className = 'n' + list.length; $('dealButtons').replaceChildren(...list.map((t, i) => { const b = el('button', d.k === 0 ? 'big' : 'alt', t); b.type = 'button'; b.addEventListener('pointerdown', e => { e.preventDefault(); pay(i); }); b.addEventListener('keydown', e => { if (e.key === 'Enter') pay(i); }); return b; })); snd.play('tap');
  }
  function pay(i) { if (sim?.phase === 'open' && sim.act(PAY + i)) { events(); dealSheet(); } }
  function use() { if (!sim || sim.phase !== 'open') return; snd.wake(); if (sim.act(ACT)) { events(); actLabel(); } else if (sim.hand >= 0) toast(`روح لاستاند ${NAMES[sim.hand]} ورصّه، أو رجّعه المخزن.`); }

  /* ── what happened since the last step ── */
  function events() {
    let goods = false;
    for (const e of sim.out.splice(0)) {
      const a = e.c && actors.get(e.c.id), x = M(e.c ? e.c.x : sim.x), z = M(e.c ? e.c.z : sim.z);
      switch (e.e) {
        case 'enter': { const p = take(e.c.look); p.root.visible = true; p.mood = 1; p.root.position.set(x, 0, z); p.root.rotation.y = -e.c.side * Math.PI / 2; actors.set(e.c.id, { p, c: e.c, x: e.c.x, z: e.c.z, px: e.c.x, pz: e.c.z, mood: 1 }); if (sim.people.length < 3) snd.play('enter'); break; }
        case 'pick': goods = true; if (a) { a.p.hop = .25; a.ask = null; } break;
        case 'where': if (a) { a.mood = .1; a.ask = `فين ال${NAMES[e.f]}؟`; } snd.play('wrong'); break;
        case 'none': if (a) { a.mood = -.6; a.ask = null; a.p.no = .6; } float(x, 1.9, z, `مفيش ${NAMES[e.f]}!`, 'bad'); break;
        case 'dear': if (a) { a.mood = -.3; a.p.no = .7; } float(x, 1.9, z, ['غالية يا عم!', 'كتير أوي!', 'لا يا سيدي'][e.c.id % 3], 'bad'); break;
        case 'deal': if (!sim.atCounter) snd.play('vip'); break;
        case 'paid': {
          if (a) { a.mood = e.how === 'short' ? -.4 : 1; a.p.hop = .4; carryBag(a.p); } snd.play('serve', Math.min(8, sim.today.served % 9)); buzz(16); shop.burst(new T.Vector3(2.4, 1.3, 2.3), 10, ['#f2b632', '#ffe08a', '#d98f1f']);
          float(2.2, 1.9, 2.3, `+${fmt(e.money + e.tip)} ج`, 'gold'); if (e.how === 'short') toast('الباقي كان ناقص. اخد حقه وزعل.'); else if (e.how === 'over') toast('رجّعتله زيادة عن حقه!'); else if (e.how === 'firm') float(2.2, 2.3, 2.3, 'مشيت على كلامك'); break;
        }
        case 'leave': if (e.why === 'slow') { if (a) { a.mood = -1; a.storm = true; } float(x, 2, z, 'زهقت من الطابور!', 'bad'); snd.play('leave'); buzz(90); } else if (e.why === 'deal') { if (a) { a.mood = -1; a.storm = true; } float(x, 2, z, 'خلاص، مش عايز!', 'bad'); snd.play('leave'); goods = true; } else if (e.why === 'nothing' && a) a.mood = -.5; break;
        case 'take': goods = true; hold(sim.hand, sim.kg); snd.play('undo'); buzz(12); break;
        case 'put': goods = true; hold(-1); snd.play('undo'); break;
        case 'fill': goods = true; hold(sim.hand, sim.kg); filled++; snd.play('add', 4); snd.play('add', 8); buzz(14); float(M(STAND_X[e.f]), 1.6, M(STAND_Z[e.f]), `+${e.n} كيلو`); break;
        case 'pack': goods = true; snd.play('add', 6); float(M(sim.x), 1.9, M(sim.z), `${e.n} كيلو ${NAMES[e.f]}`); if (sim.packed) say('الطلب كمل، وصّله للموتوسيكل'); break;
        case 'spill': shop.spill(sim.spill); snd.play('wrong'); say('في عصير اتدلق، نضّفه'); break;
        case 'clean': shop.spill(-1); snd.play('tea'); float(M(sim.x), 1.9, M(sim.z), 'المحل بيلمع'); break;
        case 'ring': shop.ring(true); say('التليفون بيرن'); snd.play('vip'); break;
        case 'answer': shop.ring(false); snd.play('level'); callRider(); say('طلب دليفري'); break;
        case 'deliver': snd.play('best'); buzz([20, 30, 20]); shop.burst(new T.Vector3(M(BIKE[0]), 1.5, M(BIKE[1])), 26, ['#f2b632', '#e2683c', '#6fa04f', '#fff3d6'], 3); float(M(BIKE[0]) + .6, 1.9, M(BIKE[1]), `+${fmt(e.n)} ج`, 'gold'); if (rider) rider.hop = .5; setTimeout(() => { if (rider && !sim?.order) rider.root.visible = false; }, 2600); break;
        case 'missed': shop.ring(false); goods = true; if (e.on) { toast('الطلب اتأخر واتلغى.'); snd.play('leave'); } if (rider) rider.root.visible = false; break;
        case 'night': goods = true; hold(-1); actors.forEach(q => give(q.p)); actors.clear(); bubbles.forEach(b => b.remove()); bubbles.clear(); shop.spill(-1); planning(); break;
        case 'over': over(); break;
      }
    }
    if (goods && sim) shop.goods(sim, f => sim.price(f));
  }
  function over() {
    store.write('g.week', null); store.write('g.shopTaught', true); snd.stopMusic(); const s = sim; for (const id of ['shopHud', 'act', 'deal', 'order', 'stick', 'labels', 'hint']) $(id).hidden = true; bubbles.forEach(b => b.remove()); bubbles.clear(); shop.pin(null); hold(-1);
    ended({ seed: run.seed, log: s.log, score: s.score, challenge: run.challenge, kind: run.kind }, { served: s.served, rating: s.rating, cash: s.cash, broke: s.cash < 0, days: s.days });
  }

  /* ── what is on the screen besides the shop ── */
  function hud() {
    if (!sim) return; const h = 9 + sim.clock / DAY * 13, hh = Math.min(22, h), text = `${(Math.floor(hh) + 11) % 12 + 1}:${hh % 1 >= .5 ? '30' : '00'} ${hh >= 12 ? 'م' : 'ص'}`; if (text !== clockText) { clockText = text; $('clock').textContent = text; } $('dayBar').style.transform = `scaleX(${clamp(sim.clock / DAY)})`; $('dayName').textContent = DAY_NAMES[sim.day]; $('stars').style.setProperty('--r', sim.rating + '%'); $('stars').setAttribute('aria-label', `التقييم ${(sim.rating / 20).toFixed(1)} من 5`); shop.light(sim.phase === 'open' ? clamp(sim.clock / DAY) * .97 : .12); shop.hands(hh);
  }
  function actLabel() {
    const w = sim.can, b = $('act'), key = w ? w.k + (w.f ?? '') : ''; if (key === lastAct) return; lastAct = key; b.classList.toggle('off', !w); b.classList.toggle('call', w?.k === 'answer'); b.classList.toggle('idle', !w && sim.hand < 0); b.replaceChildren(); if (w) { if (w.f != null) b.append(pic(w.f)); b.append(el('span', '', DO[w.k])); if (w.k === 'fill' || w.k === 'pack' || w.k === 'deliver') b.classList.add('go'); else b.classList.remove('go'); } else { b.classList.remove('go'); b.append(el('span', '', sim.hand >= 0 ? `معاك ${NAMES[sim.hand]}` : '...')); }
  }
  function labels() {
    const L = $('labels').children; for (let f = 0; f < FRUITS; f++) { const b = L[f]; if (!b) return; const on = f < sim.open && (sim.stand[f] <= 6 || sim.hand === f); b.hidden = !on; if (!on) continue; const [x, y] = project(M(STAND_X[f]), .5, M(STAND_Z[f]) + .62); b.style.transform = `translate(${x}px,${y}px) translate(-50%,-50%)`; const t = sim.stand[f] ? sim.stand[f] + ' كيلو' : 'فاضي'; if (b.textContent !== t) b.textContent = t; b.className = 'kg' + (sim.hand === f ? ' here' : sim.stand[f] ? '' : ' none'); }
  }
  function order() {
    const o = sim.order, on = !!o?.on; $('order').hidden = !on; if (!on) return; const key = o.got.join(); if ($('order').dataset.k !== key) { $('order').dataset.k = key; $('orderItems').replaceChildren(...o.need.flatMap((n, f) => { if (!n) return []; const s = el('span', o.got[f] === n ? 'ok' : ''); s.append(pic(f), el('b', '', `${o.got[f]}/${n}`)); return [s]; })); $('orderPay').textContent = fmt(o.total) + ' ج'; } $('orderTime').style.transform = `scaleX(${clamp(o.left / 1350)})`; $('order').classList.toggle('late', o.left < 300);
  }
  function talk() { // one small bubble over whoever wants something
    for (const [id, a] of actors) {
      const c = a.c, front = sim.queue[0] === c; let text = '', f = -1, cls = ''; if (c.s === 1 && a.ask) { text = a.ask; cls = 'ask'; } else if (c.s === 0 || c.s === 1) { f = c.want[c.at]?.[0]; text = c.want[c.at]?.[1]; } else if (c.s === 2 && !c.path.length) { cls = 'q'; text = front && c.deal && !sim.atCounter ? 'الحساب!' : ''; }
      let b = bubbles.get(id); if (!cls && f < 0) { if (b) { b.remove(); bubbles.delete(id); } continue; } if (!b) { b = el('span', 'say'); $('bubbles').append(b); bubbles.set(id, b); }
      const key = cls + f + text; if (b.dataset.k !== key) { b.dataset.k = key; b.className = 'say ' + cls; b.replaceChildren(); if (f >= 0) b.append(pic(f)); if (text) b.append(el('b', '', text)); if (cls === 'q') { const t = el('span', 'time'); t.append(el('i')); b.append(t); } }
      if (cls === 'q') { const i = b.querySelector('i'), k = c.pat / 900; i.style.transform = `scaleX(${clamp(k)})`; i.style.background = k > .5 ? 'var(--good)' : k > .25 ? 'var(--gold)' : 'var(--bad)'; }
      const p = a.p.root.position, [x, y] = project(p.x, 1.95, p.z); b.style.transform = `translate(${x}px,${y}px) translate(-50%,-100%)`;
    }
  }
  /** Shows a beginner the next useful thing, until they have served a few people. */
  function guide() {
    if (!lesson) { return; } if (sim.served >= 3 && filled >= 4) { lesson = false; store.write('g.shopTaught', true); shop.pin(null); $('hint').hidden = true; return; }
    let at = null, text = ''; const c = sim.queue[0], touch = matchMedia('(pointer:coarse)').matches;
    if (sim.t < 45 && sim.dir === STOP) text = touch ? 'اسحب صباعك في أي مكان علشان تتحرك' : 'اتحرك بالأسهم، والمسطرة علشان تشيل وترصّ';
    else if (c?.deal && sim.hand < 0) { if (!sim.atCounter) { at = [3.45, 2.3]; text = 'زبون مستني، روح للكاشير'; } }
    else if (sim.hand >= 0) { const f = sim.hand; if (sim.stand[f] < sim.cap) { at = [M(STAND_X[f]), M(STAND_Z[f]) + .1]; text = `رصّ ال${NAMES[f]} على الاستاند بتاعه`; } else { at = [M(SPOT_X[f]), -4]; text = 'الاستاند مليان، رجّع القفص'; } }
    else { let f = -1; for (let i = 0; i < sim.open; i++) if (sim.store[i] && sim.stand[i] <= sim.cap - 10 && (f < 0 || sim.stand[i] < sim.stand[f])) f = i; if (f >= 0) { at = [M(SPOT_X[f]), -3.9]; text = `شيل قفص ${NAMES[f]} من المخزن`; } }
    if (at) shop.pin(at[0], at[1], 2.2); else shop.pin(null); const h = $('hint'); h.hidden = !text || !$('deal').hidden; if (h.textContent !== text) h.textContent = text;
  }

  /* ── every frame ── */
  function steer() { let d = STOP; if (stick) { const l = Math.hypot(stick.dx, stick.dy); if (l > 12) d = Math.round(Math.atan2(stick.dy, stick.dx) / Math.PI * 16); } else if (keys.size) { const x = (keys.has('r') ? 1 : 0) - (keys.has('l') ? 1 : 0), y = (keys.has('d') ? 1 : 0) - (keys.has('u') ? 1 : 0); if (x || y) d = Math.round(Math.atan2(y, x) / Math.PI * 16); } if (d !== STOP) d = (d + 32) % 32; wantDir = d; }
  function frame(dt, paused) {
    demo += dt; if (paused) return;
    if (!sim) { extras.forEach((p, i) => { p.update(dt, 'wait', 1); if (i && Math.random() < dt * .05) p.hop = .3; }); me.update(dt, 'wait', 1); shop.follow(Math.sin(demo * .16) * 2.2, 1.1 + Math.sin(demo * .11) * .5, dt, true); shop.update(dt); return; }
    if (sim.phase === 'open') {
      steer(); acc += dt * TICKS; let n = 0;
      while (acc >= 1 && n++ < 6 && sim?.phase === 'open') { acc--; if (wantDir !== sim.dir && (wantDir === STOP || sim.t - sent >= 2)) { if (sim.act(wantDir)) sent = sim.t; } me.px = me.x; me.pz = me.z; for (const a of actors.values()) { a.px = a.x; a.pz = a.z; } sim.step(); me.x = sim.x; me.z = sim.z; for (const a of actors.values()) { a.x = a.c.x; a.z = a.c.z; } if (sim.out.length) events(); } if (n >= 6) acc = 0; if (!sim) return;
      if ((saveAt -= dt) < 0) { saveAt = 6; save(); }
    }
    const k = clamp(acc), mx = M(mix(me.px ?? sim.x, me.x ?? sim.x, k)), mz = M(mix(me.pz ?? sim.z, me.z ?? sim.z, k)), moving = sim.phase === 'open' && sim.dir !== STOP && sim.busy <= 0; me.root.position.set(mx, 0, mz);
    if (moving) face(me, Math.PI / 2 - sim.dir * Math.PI / 16, dt); else if (sim.atCounter && sim.queue.length) face(me, -Math.PI / 2, dt); me.update(dt, sim.hand >= 0 ? (moving ? 'bagwalk' : 'bag') : moving ? 'walk' : 'wait', 1); if (crate) crate.rotation.x = moving ? Math.sin(demo * 11) * .03 : 0;
    const gone = []; for (const [id, a] of actors) { if (a.c.s === 9) { gone.push(id); continue; } const x = M(mix(a.px, a.x, k)), z = M(mix(a.pz, a.z, k)), dx = a.x - a.px, dz = a.z - a.pz, go = !!(dx || dz); a.p.root.position.set(x, 0, z); if (go) face(a.p, Math.atan2(dx, dz), dt); else if (a.c.s === 1) face(a.p, Math.atan2(M(STAND_X[a.c.want[a.c.at][0]]) - x, .2), dt); else if (a.c.s === 2) face(a.p, sim.queue[0] === a.c ? Math.PI / 2 : Math.PI, dt); const m = a.c.s === 2 ? Math.min(a.mood, a.c.pat / 450 - .8) : a.mood; a.p.update(dt, go ? (a.p.bag ? 'bagwalk' : a.storm ? 'storm' : 'walk') : a.p.bag ? 'bag' : 'wait', m); } gone.forEach(id => { give(actors.get(id).p); actors.delete(id); bubbles.get(id)?.remove(); bubbles.delete(id); });
    if (helper?.root.visible) helper.update(dt, 'wait', 1); if (rider?.root.visible) rider.update(dt, 'wait', sim.order && sim.order.left < 300 ? -.2 : 1);
    shop.follow(mx, mz, dt); shop.update(dt);
    if (shownCash !== sim.cash) { const d = sim.cash - shownCash; shownCash += Math.abs(d) < 2 ? d : Math.sign(d) * Math.ceil(Math.abs(d) * Math.min(1, dt * 8)); $('cash').textContent = fmt(shownCash) + ' ج'; } else if (!$('cash').textContent) $('cash').textContent = fmt(shownCash) + ' ج';
    if (sim.phase === 'open') { hud(); actLabel(); labels(); order(); talk(); dealSheet(); guide(); }
  }

  /* ── hands ── */
  const view = $('view'), knob = $('stick');
  function down(e) { if (!sim || sim.phase !== 'open' || stick) return; snd.wake(); stick = { id: e.pointerId, x: e.clientX, y: e.clientY, dx: 0, dy: 0 }; try { view.setPointerCapture(e.pointerId); } catch { } knob.hidden = false; knob.style.transform = `translate(${e.clientX}px,${e.clientY}px)`; knob.firstElementChild.style.transform = ''; }
  function moveTo(e) { if (!stick || e.pointerId !== stick.id) return; stick.dx = e.clientX - stick.x; stick.dy = e.clientY - stick.y; const l = Math.hypot(stick.dx, stick.dy), m = 46; if (l > m * 1.7) { const k = 1 - m * 1.7 / l; stick.x += stick.dx * k; stick.y += stick.dy * k; stick.dx = e.clientX - stick.x; stick.dy = e.clientY - stick.y; knob.style.transform = `translate(${stick.x}px,${stick.y}px)`; } const c = Math.min(1, m / (l || 1)); knob.firstElementChild.style.transform = `translate(${stick.dx * c}px,${stick.dy * c}px)`; }
  function up(e) { if (stick && e.pointerId === stick.id) { stick = null; knob.hidden = true; } }
  view.addEventListener('pointermove', moveTo); view.addEventListener('pointerup', up); view.addEventListener('pointercancel', up); view.addEventListener('lostpointercapture', up);
  const KEY = { ArrowUp: 'u', KeyW: 'u', ArrowDown: 'd', KeyS: 'd', ArrowLeft: 'l', KeyA: 'l', ArrowRight: 'r', KeyD: 'r' };
  function key(e, on) { if (!sim || sim.phase !== 'open') return false; const k = KEY[e.code]; if (k) { if (on) keys.add(k); else keys.delete(k); e.preventDefault(); return true; } if (!on || e.repeat) return false; if (e.code === 'Space' || e.code === 'KeyE' || e.code === 'Enter' && e.target === document.body) { e.preventDefault(); use(); return true; } if (e.key >= '1' && e.key <= '3') { pay(+e.key - 1); return true; } return false; }
  $('act').addEventListener('pointerdown', e => { e.preventDefault(); use(); }); $('openShop').addEventListener('click', openDoors); $('suggest').addEventListener('click', suggest); $('nextDay').addEventListener('click', () => { snd.play('tap'); planning(false); }); document.querySelectorAll('#plan .seg button').forEach(b => b.addEventListener('click', () => { tab = b.dataset.tab; snd.play('tap'); paintPlan(); $('planList').scrollTop = 0; }));

  return {
    shop, warm, attract, begin, carryOn, saved, save, frame, down, key, bill, clear,
    get running() { return !!sim && !sim.over; }, get playing() { return sim?.phase === 'open'; }, get sim() { return sim; }, get run() { return run; },
    resize(w, h) { size = [w, h]; shop.resize(w, h); }, rest() { stick = null; knob.hidden = true; keys.clear(); if (sim?.phase === 'open') { acc = 0; } }, drop() { save(); sim = null; clear(); },
    render() { renderer.render(shop.scene, shop.camera); },
  };
}
