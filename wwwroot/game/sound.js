// Every sound is made on the spot, so there is nothing to download.
let ac, out, music, noiseBuf, timer = 0, beat = 0, next = 0, tempo = 104, playing = false;
let muted = false; try { muted = localStorage.getItem('g.mute') === '1'; } catch { }
export const isMuted = () => muted;
export function setMuted(v) { muted = v; try { localStorage.setItem('g.mute', v ? '1' : '0'); } catch { } if (out) out.gain.setTargetAtTime(v ? 0 : .9, ac.currentTime, .02); }
export function wake() {
  if (!ac) {
    const C = window.AudioContext || window.webkitAudioContext; if (!C) return;
    ac = new C(); const comp = ac.createDynamicsCompressor(); out = ac.createGain(); out.gain.value = muted ? 0 : .9; music = ac.createGain(); music.gain.value = .34; music.connect(out); out.connect(comp); comp.connect(ac.destination);
    noiseBuf = ac.createBuffer(1, ac.sampleRate, ac.sampleRate); const d = noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  }
  if (ac.state === 'suspended') ac.resume();
}
export const sleep = () => { if (ac && ac.state === 'running') ac.suspend(); };
function tone(f, t, len, { type = 'sine', vol = .3, to, dest = out, attack = .004 } = {}) {
  const o = ac.createOscillator(), g = ac.createGain(); o.type = type; o.frequency.setValueAtTime(f, t); if (to) o.frequency.exponentialRampToValueAtTime(to, t + len);
  g.gain.setValueAtTime(.0001, t); g.gain.linearRampToValueAtTime(vol, t + attack); g.gain.exponentialRampToValueAtTime(.0001, t + len); o.connect(g).connect(dest); o.start(t); o.stop(t + len + .03);
}
function hiss(t, len, freq, q, vol, dest = out) {
  const s = ac.createBufferSource(), f = ac.createBiquadFilter(), g = ac.createGain(); s.buffer = noiseBuf; f.type = 'bandpass'; f.frequency.value = freq; f.Q.value = q;
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.0001, t + len); s.connect(f).connect(g).connect(dest); s.start(t, Math.random() * .5, len + .05);
}
const S = {
  add: (t, n = 0) => { tone(300 + n * 26, t, .11, { to: 175 + n * 16, vol: .42 }); hiss(t, .05, 1500, 1, .22); },
  undo: t => { tone(330, t, .12, { to: 190, type: 'triangle', vol: .25 }); },
  serve: (t, n = 0) => { [0, 4, 7, 12].forEach((k, i) => tone(523 * 2 ** ((k + Math.min(n, 8)) / 12), t + i * .055, .3, { type: 'triangle', vol: .24 })); hiss(t + .02, .22, 5200, 3, .16); tone(2350, t + .24, .5, { vol: .1 }); tone(3140, t + .3, .55, { vol: .09 }); },
  wrong: t => { tone(196, t, .16, { type: 'square', vol: .11 }); tone(147, t + .15, .27, { type: 'square', vol: .12 }); },
  leave: t => { [392, 349, 311, 262].forEach((f, i) => tone(f, t + i * .11, .2, { type: 'sawtooth', vol: .07 })); },
  enter: t => { tone(1568, t, .5, { vol: .09 }); tone(2093, t + .09, .6, { vol: .07 }); },
  vip: t => [784, 988, 1175, 1568].forEach((f, i) => tone(f, t + i * .07, .5, { vol: .1, type: 'triangle' })),
  tea: t => { for (let i = 0; i < 9; i++) tone(500 + i * 70 + Math.random() * 60, t + i * .05, .07, { vol: .12 }); tone(1900, t + .5, .5, { vol: .09 }); },
  level: t => [523, 659, 784, 1047, 1319].forEach((f, i) => tone(f, t + i * .085, .4, { type: 'triangle', vol: .18 })),
  over: t => { [523, 494, 440, 392, 330, 294].forEach((f, i) => tone(f, t + i * .16, .4, { type: 'triangle', vol: .2 })); },
  best: t => [523, 659, 784, 1047, 784, 1047, 1319].forEach((f, i) => tone(f, t + i * .12, .45, { type: 'triangle', vol: .2 })),
  tap: t => tone(660, t, .06, { vol: .14, to: 520 }), tick: t => hiss(t, .03, 3200, 6, .3),
};
export const play = (name, n) => { if (ac && !muted && ac.state === 'running') S[name](ac.currentTime + .005, n); };

// darbuka (maqsum) with a plucked tune in hijaz
const scale = [293.7, 311.1, 370, 392, 440, 466.2, 523.3, 587.3];
const tune = [4, -1, 3, 2, 3, -1, 1, 0, -1, 0, 1, 2, 3, -1, 4, -1, 5, 4, 3, 4, -1, 3, 2, 1, 0, -1, 2, 1, 0, -1, -1, -1, 7, -1, 6, 5, 4, -1, 5, 4, 3, -1, 4, 3, 2, -1, 1, 2, 3, 2, 1, 0, 1, -1, 2, -1, 0, -1, 0, 1, 0, -1, -1, -1], drum = 'DT.TD.Tk';
function pluck(f, t, vol) { tone(f, t, .34, { type: 'triangle', vol, dest: music }); tone(f * 2.003, t, .16, { type: 'sawtooth', vol: vol * .16, dest: music }); hiss(t, .02, 2600, 2, vol * .35, music); }
function schedule() {
  if (!playing || !ac || ac.state !== 'running') return;
  while (next < ac.currentTime + .25) {
    const len = 60 / tempo / 2, d = drum[beat % 8], bar = Math.floor(beat / 64);
    if (d === 'D') { tone(118, next, .24, { to: 62, vol: .95, dest: music }); hiss(next, .03, 420, 1, .4, music); } else if (d === 'T') hiss(next, .06, 2900, 3.5, .75, music); else if (d === 'k') hiss(next, .035, 3900, 4, .38, music);
    if (beat % 2) hiss(next, .025, 8200, 5, .22, music);
    if (bar % 4 !== 3) { const n = tune[beat % 64]; if (n >= 0) pluck(scale[n] * (bar % 2 ? 1 : .5), next, .42); }
    if (beat % 8 === 0) tone(73.4, next, len * 3, { type: 'triangle', vol: .4, dest: music }); if (beat % 8 === 4) tone(98, next, len * 2.5, { type: 'triangle', vol: .3, dest: music });
    next += len; beat++;
  }
}
export function startMusic() { if (!ac) return; playing = true; next = ac.currentTime + .08; clearInterval(timer); timer = setInterval(schedule, 70); }
export function stopMusic() { playing = false; clearInterval(timer); beat = 0; }
export const setTempo = level => { tempo = Math.min(168, 100 + level * 5); };
export const resync = () => { if (ac) next = ac.currentTime + .08; };
