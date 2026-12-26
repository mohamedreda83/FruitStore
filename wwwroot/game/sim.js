// The rules of the game, and nothing else. Services/GameSim.cs is the same code in C#: the server replays
// every run from its seed and taps, so both files must change together (whole numbers only, same order).
export const TICKS = 30, FRUITS = 8, MAX_TICKS = 108000;
export const UNDO = 11, TEA = 12, SERVE = 8;
const SEATS = [1, 0, 2];
const int = Math.trunc;

export class Sim {
  constructor(seed) {
    this.r = seed >>> 0; this.t = 0; this.score = 0; this.lives = 3; this.combo = 0; this.bestCombo = 0;
    this.served = 0; this.tea = 1; this.bag = []; this.seats = [null, null, null];
    this.wait = 20; this.last = -9; this.over = false; this.id = 0; this.log = []; this.out = [];
  }
  rnd(n) {
    this.r = (this.r + 0x6D2B79F5) >>> 0;
    let t = this.r;
    t = Math.imul(t ^ (t >>> 15), t | 1) >>> 0;
    t = (t ^ ((t + Math.imul(t ^ (t >>> 7), t | 61)) >>> 0)) >>> 0;
    return ((t ^ (t >>> 14)) >>> 0) % n;
  }
  get level() { return int(this.served / 5); }
  get open() { return Math.min(FRUITS, 4 + int(this.level / 2)); }
  get multiplier() { return 1 + Math.min(4, int(this.combo / 3)); }

  step() {
    if (this.over) return;
    if (++this.t >= MAX_TICKS) { this.over = true; this.out.push({ e: 'over' }); return; }
    let busy = 0;
    for (let i = 0; i < 3; i++) {
      const c = this.seats[i];
      if (!c) continue;
      if (c.enter > 0) { c.enter--; busy++; continue; }
      if (--c.left > 0) { busy++; continue; }
      this.leave(i);
      if (this.over) return;
    }
    const l = this.level;
    if (busy < (l >= 3 ? 3 : l >= 1 ? 2 : 1) && --this.wait <= 0) this.spawn(l);
  }
  leave(i) {
    this.out.push({ e: 'leave', i, c: this.seats[i] });
    this.seats[i] = null; this.lives--; this.combo = 0;
    if (this.lives <= 0) { this.over = true; this.out.push({ e: 'over' }); }
  }
  spawn(l) {
    const i = SEATS.find(s => !this.seats[s]);
    const look = this.rnd(8), vip = l >= 1 && this.rnd(8) === 0;
    const kinds = 1 + this.rnd(Math.min(3, 1 + int(l / 2))), most = Math.min(4, 2 + int(l / 3)), open = this.open;
    const want = [0, 0, 0, 0, 0, 0, 0, 0];
    let total = 0;
    for (let k = 0; k < kinds; k++) { const f = this.rnd(open), q = 1 + this.rnd(most); want[f] += q; total += q; }
    let max = Math.max(90, 600 - 27 * l) + total * Math.max(12, 40 - l);
    if (vip) max = int(max * 3 / 4);
    this.seats[i] = { id: ++this.id, look, vip, want, total, max, left: max, enter: 30 };
    this.wait = Math.max(12, 70 - 6 * l);
    this.out.push({ e: 'enter', i, c: this.seats[i] });
  }

  /** One tap. False when it does nothing; only taps that count are logged. */
  act(code) {
    if (this.over || this.t - this.last < 2 || !this.apply(code)) return false;
    this.last = this.t; this.log.push(this.t, code);
    return true;
  }
  apply(code) {
    if (code >= 0 && code < FRUITS) {
      if (code >= this.open || this.bag.length >= 12) return false;
      this.bag.push(code); this.out.push({ e: 'add', f: code });
      return true;
    }
    if (code === UNDO) {
      if (!this.bag.length) return false;
      this.out.push({ e: 'undo', f: this.bag.pop() });
      return true;
    }
    if (code === TEA) {
      if (this.tea <= 0) return false;
      this.tea--;
      for (const c of this.seats) if (c) c.left = Math.min(c.max, c.left + int(c.max * 2 / 5));
      this.out.push({ e: 'tea' });
      return true;
    }
    const i = code - SERVE, c = i >= 0 && i < 3 ? this.seats[i] : null;
    if (!c || c.enter > 0 || !this.bag.length) return false;
    const have = [0, 0, 0, 0, 0, 0, 0, 0];
    for (const f of this.bag) have[f]++;
    if (!have.every((n, f) => n === c.want[f])) {
      this.combo = 0; c.left -= int(c.max / 5);
      this.out.push({ e: 'wrong', i, c });
      if (c.left <= 0) this.leave(i);
      return true;
    }
    const gain = (10 * c.total + int(20 * c.left / c.max)) * this.multiplier * (c.vip ? 2 : 1), before = this.level;
    this.score += gain; this.served++; this.combo++; this.bestCombo = Math.max(this.bestCombo, this.combo);
    if (this.served % 8 === 0) this.tea = Math.min(2, this.tea + 1);
    this.seats[i] = null; this.bag = [];
    this.out.push({ e: 'serve', i, c, gain, up: this.level > before });
    return true;
  }
}
