// The rules of running the shop for a week, and nothing else. Services/ShopSim.cs is the same code in C#: the
// server replays every week from its seed and moves, so both files must change together
// (whole numbers only, same order of random draws). Distances are millimetres, 30 steps a second.
export const TICKS = 30, DAYS = 7, DAY = 2100, FRUITS = 8, START = 1500, STORE_CAP = 60, MAX_TICKS = 40000;
export const STOP = 32, ACT = 40, PAY = 41, BUY = 50, RETURN = 60, UP = 70, DOWN = 80, UPGRADE = 90, OPEN = 99;
export const COST = [30, 15, 10, 35, 25, 28, 8, 14], FAIR = [48, 26, 19, 56, 44, 46, 16, 26], SPOIL = [25, 30, 8, 6, 50, 35, 4, 35];
export const LEVELS = [80, 100, 120, 140, 160], REFUSE = [0, 4, 22, 52, 80];
export const CART = 0, FRIDGE = 1, HELPER = 2, LIGHTS = 3, SHELVES = 4, SHOES = 5;
export const PRICES = [500, 650, 1100, 550, 450, 350], WAGE = 80;
export const NORMAL = 0, HEAT = 1, MATCH = 2, RAIN = 3, WEDDING = 4, COLD = 5, FRIDAY = 6;
const FAVOUR = [[], [6, 5], [2, 1], [], [0, 3], [2, 7], []];
// the floor plan
export const STAND_X = [-200, -200, -3400, -3400, 2900, -200, -3400, 2900], STAND_Z = [2100, 100, 2100, 100, 100, -1900, -1900, -1900];
export const SPOT_X = [550, -550, -2750, -1650, 2750, 1650, -3850, 3850], BIKE = [-3300, 4500], QUEUE = [1650, 2300, 620];
const AISLE = [-1800, 1350], SIDE = [0, 1, 0, 0, 1, 0, 0, 1], POINT = [-1350, 950, -2250, -2250, 1750, -1350, -2250, 1750];
export const COUNTER = [2100, 1500, 2800, 3100], SPILLS = [[-1800, 1100], [1350, -900], [-1900, -900], [1300, 1100], [-1700, 3000], [0, 3200]];
const COS = [1000, 981, 924, 831, 707, 556, 383, 195, 0, -195, -383, -556, -707, -831, -924, -981, -1000, -981, -924, -831, -707, -556, -383, -195, 0, 195, 383, 556, 707, 831, 924, 981];
const WALLS = [...STAND_X.map((x, i) => [x - 750, STAND_Z[i] - 500, x + 750, STAND_Z[i] + 500]), COUNTER];
const int = Math.trunc, eight = () => [0, 0, 0, 0, 0, 0, 0, 0], abs = Math.abs;
const blocked = (x, z) => x < -4200 || x > 4200 || z < -3450 || z > 4700 || WALLS.some(w => x > w[0] - 250 && x < w[2] + 250 && z > w[1] - 250 && z < w[3] + 250);

export class ShopSim {
  constructor(seed) {
    this.r = seed >>> 0; this.t = 0; this.day = 0; this.phase = 'plan'; this.cash = START; this.rating = 60; this.over = false; this.score = 0; this.served = 0; this.acts = 0;
    this.store = eight(); this.stand = eight(); this.level = [1, 1, 1, 1, 1, 1, 1, 1]; this.market = eight(); this.bought = eight(); this.has = [0, 0, 0, 0, 0, 0];
    this.x = 1350; this.z = -2900; this.dir = STOP; this.busy = 0; this.hand = -1; this.kg = 0;
    this.people = []; this.queue = []; this.id = 0; this.wait = 0; this.clock = 0; this.spill = -1; this.spillAt = 0; this.dirt = 0; this.order = null; this.ringAt = 0; this.help = 0;
    this.log = []; this.out = []; this.days = [];
    this.morning();
  }
  rnd(n) {
    this.r = (this.r + 0x6D2B79F5) >>> 0;
    let t = this.r;
    t = Math.imul(t ^ (t >>> 15), t | 1) >>> 0;
    t = (t ^ ((t + Math.imul(t ^ (t >>> 7), t | 61)) >>> 0)) >>> 0;
    return ((t ^ (t >>> 14)) >>> 0) % n;
  }
  get open() { return Math.min(FRUITS, 4 + this.day); }
  get cap() { return this.has[SHELVES] ? 30 : 20; }
  get load() { return this.has[CART] ? 20 : 10; }
  get rent() { return 120 + 25 * this.day; }
  cost(f) { return int(COST[f] * this.market[f] / 100); }
  price(f) { return int(FAIR[f] * LEVELS[this.level[f]] / 100); }
  favoured(f) { return FAVOUR[this.event].includes(f); }
  rate(n) { this.rating = Math.max(0, Math.min(100, this.rating + n)); }

  morning() {
    this.event = this.day === 0 ? NORMAL : this.day === DAYS - 1 ? FRIDAY : this.rnd(6);
    for (let f = 0; f < FRUITS; f++) { this.market[f] = 78 + this.rnd(50); this.bought[f] = 0; }
    this.today = { cash: this.cash, sales: 0, tips: 0, goods: 0, spoiled: 0, kg: 0, served: 0, dear: 0, empty: 0, slow: 0, haggled: 0, orders: 0, rent: 0, wage: 0, invested: 0 };
    this.phase = 'plan';
  }
  start() {
    this.phase = 'open'; this.clock = 0; this.wait = 110; this.spill = -1; this.spillAt = this.day ? 350 + this.rnd(500) : 99999; this.dirt = 0; this.order = null; this.ringAt = this.day ? 450 + this.rnd(700) : 99999;
    this.x = 1350; this.z = -2900; this.dir = STOP; this.busy = 0; this.help = 0; this.out.push({ e: 'open' });
  }
  night() {
    const d = this.today;
    if (this.hand >= 0) { this.store[this.hand] += this.kg; this.hand = -1; this.kg = 0; }
    for (let f = 0; f < FRUITS; f++) {
      let r = SPOIL[f]; if (this.event === HEAT) r = int(r * 3 / 2); if (this.has[FRIDGE]) r = int(r / 2);
      const a = int(this.stand[f] * r / 100), b = int(this.store[f] * r / 200); this.stand[f] -= a; this.store[f] -= b; d.kg += a + b; d.spoiled += (a + b) * COST[f];
    }
    d.rent = this.rent; d.wage = this.has[HELPER] ? WAGE : 0; this.cash -= d.rent + d.wage; d.end = this.cash; d.rating = this.rating; this.days.push(d); this.dir = STOP;
    if (this.cash < 0 || this.day === DAYS - 1) { this.finish(); return; }
    this.day++; this.morning(); this.out.push({ e: 'night' });
  }
  finish() { this.over = true; this.phase = 'over'; this.score = this.cash < 0 ? 0 : Math.max(0, this.cash - START) + this.rating * 5; this.out.push({ e: 'over' }); }

  /* one thirtieth of a second */
  step() {
    if (this.over || this.phase !== 'open') return;
    this.t++; this.clock++;
    if (this.t >= MAX_TICKS) { this.finish(); return; }
    this.walk();
    if (this.clock < DAY && --this.wait <= 0) this.enter();
    for (const c of this.people.slice()) this.live(c);
    this.people = this.people.filter(c => c.s !== 9);
    this.counter(); this.floor(); this.phone();
    if (this.clock >= DAY && !this.people.length && !this.order) this.night();
  }
  walk() {
    if (this.busy > 0) { this.busy--; return; }
    if (this.dir === STOP) return;
    let v = this.has[SHOES] ? 138 : 115; if (this.hand >= 0) v = int(v * 9 / 10);
    const x = this.x + int(v * COS[this.dir] / 1000), z = this.z + int(v * COS[(this.dir + 24) % 32] / 1000);
    // catching the corner of a stand slides around it instead of stopping dead
    if (!blocked(x, this.z)) this.x = x; else for (const n of [50, -50]) if (!blocked(x, this.z + n * 6) && !blocked(this.x, this.z + n)) { this.z += n; break; }
    if (!blocked(this.x, z)) this.z = z; else for (const n of [50, -50]) if (!blocked(this.x + n * 6, z) && !blocked(this.x + n, this.z)) { this.x += n; break; }
  }
  enter() {
    let pull = 40 + this.rating; if (this.has[LIGHTS]) pull += 25; if (this.event === RAIN) pull -= 30; if (this.event === FRIDAY) pull += 40; if (this.event === MATCH && this.clock > 1050) pull += 60;
    this.wait = Math.max(34, int((118 - 7 * this.day) * 100 / Math.max(30, pull)));
    if (this.people.length >= 7) return;
    const look = this.rnd(8), kinds = 1 + this.rnd(Math.min(3, 2 + int(this.day / 3))), want = [], open = this.open; let sum = 0;
    for (let f = 0; f < open; f++) sum += this.favoured(f) ? 25 : 10;
    for (let k = 0; k < kinds; k++) {
      let n = this.rnd(sum), f = 0; while (n >= (this.favoured(f) ? 25 : 10)) { n -= this.favoured(f) ? 25 : 10; f++; }
      const q = 1 + this.rnd(3) + (this.event === WEDDING ? 1 : 0), had = want.find(w => w[0] === f); if (had) had[1] += q; else want.push([f, q]);
    }
    const side = this.rnd(2) ? 1 : -1, c = { id: ++this.id, look, want, at: 0, got: eight(), s: 0, x: side * 7000, z: 4600, a: -1, side, path: [], hold: 0, pat: 900, deal: null };
    this.people.push(c); this.route(c); this.out.push({ e: 'enter', c });
  }
  /* 0 walking to a stand, 1 at the stand, 2 in the queue, 4 leaving, 9 gone */
  route(c) {
    const f = c.want[c.at][0], a = SIDE[f], z = STAND_Z[f];
    if (c.a === a) c.path = [[AISLE[a], c.z], [AISLE[a], z], [POINT[f], z]];
    else { c.path = c.a >= 0 ? [[AISLE[c.a], c.z], [AISLE[c.a], 3300], [AISLE[a], 3300], [AISLE[a], z], [POINT[f], z]] : [[AISLE[a], 4600], [AISLE[a], z], [POINT[f], z]]; }
    c.a = a; c.s = 0;
  }
  leave(c, why) {
    const q = this.queue.indexOf(c); if (q >= 0) { this.queue.splice(q, 1); this.shift(); c.path = [[QUEUE[0] - 500, c.z], [QUEUE[0] - 500, 4600]]; } else c.path = [[AISLE[c.a], c.z], [AISLE[c.a], 4600]];
    c.path.push([c.side * 7000, 4600]); c.s = 4; c.why = why; this.out.push({ e: 'leave', c, why });
  }
  shift() { this.queue.forEach((c, i) => { const p = [QUEUE[0], QUEUE[1] + QUEUE[2] * i]; if (c.path.length) c.path[c.path.length - 1] = p; else c.path.push(p); }); }
  back(c) { for (let f = 0; f < FRUITS; f++) { this.store[f] += c.got[f]; c.got[f] = 0; } }
  live(c) {
    if (c.path.length) {
      const [x, z] = c.path[0];
      if (c.x !== x) c.x += Math.max(-62, Math.min(62, x - c.x)); else if (c.z !== z) c.z += Math.max(-62, Math.min(62, z - c.z));
      if (c.x === x && c.z === z) c.path.shift();
      if (c.path.length) return;
      if (c.s === 4) { c.s = 9; return; }
      if (c.s === 0) { c.s = 1; c.hold = 0; }
    }
    if (c.s === 1) {
      const [f, q] = c.want[c.at]; c.hold++;
      if (c.hold === 14) {
        let no = REFUSE[this.level[f]] - int((this.rating - 60) / 4); if (this.favoured(f)) no -= 15;
        if (this.rnd(100) < no) { this.today.dear++; this.rate(-1); this.out.push({ e: 'dear', c, f }); this.next(c); return; }
      }
      if (c.hold < 24) return;
      if (this.stand[f] >= q) { this.stand[f] -= q; c.got[f] += q; this.out.push({ e: 'pick', c, f, q }); this.next(c); }
      else if (c.hold === 25) this.out.push({ e: 'where', c, f });
      else if (c.hold > 190) {
        if (this.stand[f] > 0) { const n = this.stand[f]; c.got[f] += n; this.stand[f] = 0; this.out.push({ e: 'pick', c, f, q: n }); }
        this.today.empty++; this.rate(-2); this.out.push({ e: 'none', c, f }); this.next(c);
      }
    } else if (c.s === 2) {
      if (this.queue[0] === c && !c.deal) this.bargain(c);
      if (--c.pat <= 0) { this.back(c); this.today.slow++; this.rate(-4); this.leave(c, 'slow'); }
    }
  }
  next(c) {
    if (++c.at < c.want.length) { this.route(c); return; }
    if (c.got.every(n => !n)) { this.leave(c, 'nothing'); return; }
    this.queue.push(c); c.s = 2; const i = this.queue.length - 1;
    c.path = c.a === 1 ? [[QUEUE[0], c.z]] : [[AISLE[0], c.z], [AISLE[0], 3300], [QUEUE[0], 3300]]; c.path.push([QUEUE[0], QUEUE[1] + QUEUE[2] * i]);
  }
  /* what the customer at the counter says: 0 exact money or wallet, 1 a note to break, 2 haggling */
  bargain(c) {
    let total = 0, dear = 0; for (let f = 0; f < FRUITS; f++) { total += c.got[f] * this.price(f); if (c.got[f] && this.level[f] > 1) dear = 1; }
    const roll = this.rnd(100), hag = dear ? 38 : 20;
    if (roll < hag && total >= 40) { const offer = total - Math.max(5, int(total * (8 + this.rnd(11)) / 100)); c.deal = { k: 2, total, offer, half: int((total + offer) / 2) }; }
    else {
      const note = [20, 50, 100, 200].find(n => n >= total) || (int(total / 100) + 1) * 100, change = note - total;
      if (roll > 72 || change === 0) c.deal = { k: 0, total, wallet: this.rnd(2) };
      else {
        const d = [5, 10, 10, 20][this.rnd(4)], low = change > d ? change - d : change + 2 * d, list = [low, change + d], right = this.rnd(3); list.splice(right, 0, change);
        c.deal = { k: 1, total, note, change, list, right };
      }
    }
    this.out.push({ e: 'deal', c });
  }
  get atCounter() { return this.x >= 2900 && this.z >= 1300 && this.z <= 3300; }
  counter() {
    const c = this.queue[0];
    if (!this.has[HELPER] || !c || !c.deal || this.atCounter) { this.help = 0; return; }
    if (++this.help >= 80) { this.help = 0; this.paid(c, c.deal.k === 2 ? c.deal.offer : c.deal.total, 0, 'helper'); }
  }
  paid(c, money, tip, how) {
    this.cash += money + tip; this.today.sales += money; this.today.tips += tip; this.today.served++; this.served++; this.rate(c.pat > 500 ? 2 : 1); c.paid = true;
    this.out.push({ e: 'paid', c, money, tip, how }); this.leave(c, 'paid');
  }
  floor() {
    if (this.spill < 0) { if (this.clock < DAY && this.clock >= this.spillAt) { this.spill = this.rnd(SPILLS.length); this.dirt = 0; this.out.push({ e: 'spill' }); } }
    else if (++this.dirt % 150 === 0) this.rate(-1);
  }
  phone() {
    const o = this.order;
    if (!o) {
      if (this.clock !== this.ringAt) return;
      const can = []; for (let f = 0; f < this.open; f++) if (this.stand[f] + this.store[f] >= 8) can.push(f);
      if (!can.length) return;
      const need = eight(); let total = 0;
      for (let k = 0; k < 2 && can.length; k++) { const f = can.splice(this.rnd(can.length), 1)[0], q = 2 + this.rnd(3); need[f] = q; total += q * Math.max(FAIR[f], this.price(f)); }
      this.order = { need, got: eight(), on: false, left: 330, total: int(total * 5 / 4) }; this.out.push({ e: 'ring' });
    } else if (--o.left <= 0) {
      for (let f = 0; f < FRUITS; f++) this.store[f] += o.got[f];
      if (o.on) this.rate(-4); this.order = null; this.out.push({ e: 'missed', on: o.on });
    }
  }
  get packed() { const o = this.order; return !!o && o.on && o.need.every((n, f) => n === o.got[f]); }

  /* what the one button does from here */
  get can() {
    if (this.phase !== 'open' || this.busy > 0) return null;
    const { x, z, order: o } = this;
    if (this.packed && abs(x - BIKE[0]) <= 1300 && z >= 3600) return { k: 'deliver' };
    if (this.spill >= 0 && abs(x - SPILLS[this.spill][0]) <= 900 && abs(z - SPILLS[this.spill][1]) <= 900) return { k: 'clean' };
    if (o && !o.on && this.atCounter) return { k: 'answer' };
    if (z <= -2850) {
      let f = 0; for (let i = 1; i < FRUITS; i++) if (abs(x - SPOT_X[i]) < abs(x - SPOT_X[f])) f = i;
      if (this.hand === f && (this.kg >= this.load || !this.store[f])) return { k: 'put', f };
      if ((this.hand < 0 || this.hand === f) && this.store[f] > 0) return { k: 'take', f };
      if (this.hand >= 0) return { k: 'put', f: this.hand };
      return null;
    }
    let f = -1, near = 1 << 30;
    for (let i = 0; i < FRUITS; i++) { const a = abs(x - STAND_X[i]), b = abs(z - STAND_Z[i]); if (a <= 1500 && b <= 1200 && a + b < near) { near = a + b; f = i; } }
    if (f < 0) return null;
    if (o && o.on && o.got[f] < o.need[f] && this.stand[f] > 0) return { k: 'pack', f };
    if (this.hand === f && this.stand[f] < this.cap) return { k: 'fill', f };
    return null;
  }

  /** One move. False when it does nothing; only moves that count are logged. */
  act(code) {
    if (this.over || !this.apply(code)) return false;
    if (code > STOP) this.acts++;
    this.log.push(this.t, code);
    return true;
  }
  apply(code) {
    if (this.phase === 'plan') return this.plan(code);
    if (code >= 0 && code <= STOP) { if (code === this.dir) return false; this.dir = code; return true; }
    if (code === ACT) return this.use();
    const i = code - PAY, c = this.queue[0];
    if (i < 0 || i > 2 || !c || !c.deal || !this.atCounter) return false;
    const d = c.deal, tip = c.pat > 700 ? 3 : 0;
    if (d.k === 0) { if (i) return false; this.paid(c, d.total, tip, 'exact'); }
    else if (d.k === 1) {
      const over = d.list[i] - d.change;
      if (over < 0) { this.rate(-3); this.paid(c, d.total, 0, 'short'); } else this.paid(c, d.total - over, over ? 0 : tip, over ? 'over' : 'right');
    } else if (i === 0) { this.rate(1); this.today.haggled += d.total - d.offer; this.paid(c, d.offer, 0, 'offer'); }
    else {
      const yes = (i === 1 ? 74 : 45) + int((this.rating - 60) / 3);
      if (this.rnd(100) < yes) { if (i === 1) this.today.haggled += d.total - d.half; this.paid(c, i === 1 ? d.half : d.total, 0, i === 1 ? 'half' : 'firm'); }
      else { this.back(c); this.rate(-2); this.today.dear++; this.leave(c, 'deal'); }
    }
    return true;
  }
  use() {
    const w = this.can; if (!w) return false;
    const { k, f } = w, o = this.order; let n = 0;
    if (k === 'take') { n = Math.min(10, this.store[f], this.load - this.kg); this.store[f] -= n; this.hand = f; this.kg += n; }
    else if (k === 'put') { n = this.kg; this.store[f] += n; this.hand = -1; this.kg = 0; }
    else if (k === 'fill') { n = Math.min(this.kg, this.cap - this.stand[f]); this.stand[f] += n; this.kg -= n; if (!this.kg) this.hand = -1; }
    else if (k === 'pack') { n = Math.min(this.stand[f], o.need[f] - o.got[f]); this.stand[f] -= n; o.got[f] += n; }
    else if (k === 'answer') { o.on = true; o.left = 1350; }
    else if (k === 'clean') { this.spill = -1; this.spillAt = this.clock + 500 + this.rnd(500); this.busy = 18; this.rate(1); }
    else { this.cash += o.total; this.today.sales += o.total; this.today.orders++; this.rate(4); n = o.total; this.order = null; }
    this.out.push({ e: k, f, n });
    return true;
  }
  plan(code) {
    if (code === OPEN) { this.start(); return true; }
    const f = code % 10, d = this.today;
    if (code >= UPGRADE && code < UPGRADE + 6) { if (this.has[f] || this.cash < PRICES[f]) return false; this.has[f] = 1; this.cash -= PRICES[f]; d.invested += PRICES[f]; return true; }
    if (code < BUY || code >= UPGRADE || f >= this.open) return false;
    const c = this.cost(f) * 10;
    if (code < RETURN) { if (this.cash < c || this.store[f] + 10 > STORE_CAP) return false; this.cash -= c; d.goods += c; this.store[f] += 10; this.bought[f]++; return true; }
    if (code < UP) { if (!this.bought[f]) return false; this.cash += c; d.goods -= c; this.store[f] -= 10; this.bought[f]--; return true; }
    if (code < DOWN) { if (this.level[f] >= 4) return false; this.level[f]++; return true; }
    if (!this.level[f]) return false; this.level[f]--; return true;
  }
}
/** Carries a saved week on from where it stopped. Null when it doesn't fit these rules. */
export function resume(seed, log, until) {
  const s = new ShopSim(seed); let i = 0;
  while (true) {
    while (i < log.length && log[i] === s.t) { if (!s.act(log[i + 1])) return null; i += 2; }
    if (i >= log.length && (s.t >= until || s.phase !== 'open')) { s.out.length = 0; return s; }
    if (s.over || s.phase !== 'open' || log[i] < s.t) return null;
    s.step();
  }
}
