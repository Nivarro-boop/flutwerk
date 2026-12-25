import { City, type Cmd, type Options } from './city';
import { Sim } from './sim';
import { load, save } from '../save/serialize';
import { SVC } from '../data/buildings';

export type View = 'aus' | 'verkehr' | 'wert' | 'laerm' | 'schmutz' | 'glueck' | 'strom' | 'flut' | 'feuer' | 'polizei' | 'klinik' | 'schule' | 'park';
export type ToWorker =
  | { m: 'new'; opt: Options } | { m: 'load'; data: any } | { m: 'cmd'; c: Cmd; id: number } | { m: 'speed'; v: number }
  | { m: 'inspect'; id: number } | { m: 'save'; id: number } | { m: 'view'; v: View } | { m: 'problems' };

let sim: Sim | null = null, speed = 1, acc = 0, last = performance.now(), view: View = 'aus', newsSent = 0, nCars = 0, nStats = 0, nSync = 0, slowest = 0;
const post = (o: any, t: Transferable[] = []) => (self as any).postMessage(o, t);

function sync() {
  if (!sim) return; const c = sim.c, d = c.dirty, o: any = { m: 'sync' };
  if (d.roads) { o.nodes = [...c.nodes.values()]; o.edges = [...c.edges.values()]; }
  if (d.lots) o.lots = [...c.lots.values()];
  if (d.buildings) o.buildings = [...c.buildings.values()].map(b => ({ ...b, f: undefined }));
  if (d.district) o.district = c.district;
  if (d.roads || d.lots || d.buildings || d.district) { c.dirty = { roads: false, lots: false, buildings: false, district: false }; post(o); }
  if (sim.wetChanged) { sim.wetChanged = false; const w = sim.wet.slice(); post({ m: 'wet', wet: w }, [w.buffer]); }
}
function sendView() {
  if (!sim || view === 'aus') return; const s = sim, c = s.c;
  if (view === 'verkehr') return post({ m: 'view', v: view, edges: [...c.edges.keys()].map(e => [e, Math.max(s.t.slow.get(e) ?? 0, (s.t.load.get(e) ?? 0) * 0.8)]) });
  if (view === 'wert' || view === 'laerm' || view === 'schmutz') { const g = Float32Array.from(view === 'wert' ? s.value : view === 'laerm' ? s.noise : s.dirt, v => (view === 'wert' ? v / 70 : view === 'laerm' ? v / 32 : v / 16)); return post({ m: 'view', v: view, grid: g }); }
  if (view === 'glueck' || view === 'strom') return post({ m: 'view', v: view, buildings: [...c.buildings.values()].filter(b => view === 'strom' || !SVC[b.k]).map(b => [b.id, view === 'glueck' ? b.hap / 100 : b.power && b.water ? 1 : b.power || b.water ? 0.4 : 0]) });
  if (view === 'flut') return post({ m: 'view', v: view });
  post({ m: 'view', v: view, edges: [...c.edges.keys()].map(e => [e, 1 - (s.cover.get(e)?.[view as 'feuer'] ?? 0)]) });
}
function stats() { if (!sim) return; const c = sim.c, news = c.news.splice(0); post({ m: 'stats', s: sim.stats(), news, tax: c.tax, budget: c.budget, policy: c.policy, loans: c.loans, lines: [...c.lines.values()], undo: c.undoStack.length, ms: slowest }); slowest = 0; newsSent++; }
function inspect(id: number) {
  const b = sim?.c.buildings.get(id); if (!b || !sim) return post({ m: 'inspect', b: null });
  const people = [...sim.c.homes.values()].filter(h => h.home === id || h.work === id).slice(0, 8).map(h => { const w = sim!.c.buildings.get(h.work); return { ...h, job: w ? (SVC[w.k]?.name ?? { C: 'Laden', I: 'Fabrik', O: 'Büro', R: '' }[w.k as 'C']) : null, wx: w?.x, wz: w?.z }; });
  post({ m: 'inspect', b, people });
}
function start(s: Sim) { sim = s; speed = 1; acc = 0; Object.assign(s.c.dirty, { roads: true, lots: true, buildings: true, district: true }); s.wetChanged = true; post({ m: 'world', opt: s.c.opt }); sync(); stats(); }

self.onmessage = (ev: MessageEvent<ToWorker>) => {
  const q = ev.data;
  try {
    if (q.m === 'new') start(new Sim(new City(q.opt)));
    else if (q.m === 'load') start(load(q.data));
    else if (q.m === 'speed') speed = q.v;
    else if (q.m === 'view') { view = q.v; sendView(); }
    else if (!sim) return;
    else if (q.m === 'cmd') { const r = sim.c.exec(q.c); post({ m: 'res', id: q.id, t: q.c.t, r }); sync(); stats(); }
    else if (q.m === 'inspect') inspect(q.id);
    else if (q.m === 'problems') post({ m: 'problems', p: sim.problems() });
    else if (q.m === 'save') post({ m: 'saved', id: q.id, data: save(sim), pop: sim.pop, day: sim.c.day });
  } catch (e) { post({ m: 'error', text: (e as Error).message, on: q.m }); }
};
setInterval(() => {
  const now = performance.now(), dt = Math.min(0.25, (now - last) / 1000); last = now; if (!sim) return;
  if (speed && !sim.c.lost) { acc += dt * 10 * speed; const end = now + 60; while (acc >= 1 && performance.now() < end) { const a = performance.now(); sim.step(); slowest = Math.max(slowest, performance.now() - a); acc--; } if (acc > 5) acc = 5; }
  nCars += dt; if (nCars > 0.095) { nCars = 0; const p = sim.t.positions(sim.levelAt(sim.c.tick / 50)); post({ m: 'cars', p, tick: sim.c.tick }, [p.buffer]); }
  nSync += dt; if (nSync > 0.3) { nSync = 0; sync(); }
  nStats += dt; if (nStats > 0.5) { nStats = 0; stats(); sendView(); }
}, 25);
