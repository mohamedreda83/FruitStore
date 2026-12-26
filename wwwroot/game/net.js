// Talks to the shop when there is a connection; without one the game goes on with what it last knew.
const read = (k, d) => { try { return JSON.parse(localStorage.getItem(k)) ?? d; } catch { return d; } }, write = (k, v) => { try { localStorage.setItem(k, JSON.stringify(v)); } catch { } };
export const store = { read, write };
export const net = { state: read('g.state', { open: true, publicPlay: true, friendsPlay: true, showBoard: true, prizes: [] }), online: false };

async function call(path, body) {
  const ctl = new AbortController(), stop = setTimeout(() => ctl.abort(), 9000);
  try {
    const r = await fetch('/api/game/' + path, { signal: ctl.signal, cache: 'no-store', credentials: 'same-origin', ...(body && { method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: net.token || '' }, body: JSON.stringify(body) }) });
    const data = await r.json().catch(() => null);
    if (!r.ok) throw Object.assign(new Error(data?.message || 'حصلت مشكلة، جرّب تاني.'), { status: r.status });
    if (!data) throw new Error('حصلت مشكلة، جرّب تاني.');
    net.online = true; return data;
  } catch (e) { if (!e.status) { net.online = false; e.message = 'مفيش نت دلوقتي.'; } throw e; } finally { clearTimeout(stop); }
}
export async function refresh(code) {
  const s = await call('state' + (code ? '?c=' + encodeURIComponent(code) : '')); net.token = s.token; delete s.token; net.state = s; write('g.state', { ...s, challenge: null }); return s;
}
export const board = (scope, mode) => call('board?scope=' + scope + '&mode=' + mode);
export const challenges = () => call('challenges');

/** Finished runs wait here until they reach the server, also across restarts and sign-in. */
export const pending = () => read('g.runs', []);
export function keep(run) { const l = pending(); l.push(run); const best = m => l.filter(r => (r.mode || 0) === m).sort((a, b) => b.score - a.score).slice(0, 5); write('g.runs', [...best(1), ...best(0)]); }
let sending = null;
export function flush() { return sending ??= send().finally(() => { sending = null; }); }
async function send() {
  const results = new Map();
  if (!net.state.me) return results;
  for (const run of pending()) {
    let r; try { r = await call('run', { mode: run.mode || 0, seed: run.seed, log: run.log, challenge: run.challenge || null }); }
    catch (e) { if (!e.status || e.status === 429 || e.status >= 500 || e.status === 401) break; r = { error: e.message }; }
    write('g.runs', pending().filter(x => x.id !== run.id)); results.set(run.id, r);
  }
  return results;
}
export const makeChallenge = run => call('challenge', { mode: run.mode || 0, seed: run.seed, log: run.log });
