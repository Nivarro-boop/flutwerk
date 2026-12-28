import { City, type Options } from '../sim/city';
import { Sim } from '../sim/sim';
import { MILESTONES } from '../data/progress';

export const SAVE_VERSION = 1;
export interface SaveData { v: number; opt: Options; [k: string]: any }
const CITY = ['tick', 'nextId', 'money', 'loans', 'district', 'tax', 'budget', 'policy', 'stage', 'taskList', 'doneTasks', 'milestonesDone', 'won', 'lost', 'news'] as const;
const SIM = ['demand', 'net', 'happy', 'edu', 'hist', 'surge', 'nextSurge', 'surges', 'weather', 'weatherEnd', 'ridersYesterday', 'broke', 'pop', 'unemployed', 'ledger', 'goods', 'sums'] as const;

export function save(s: Sim): SaveData {
  const c = s.c as any, o: SaveData = { v: SAVE_VERSION, opt: c.opt, rand: c.rand.state };
  for (const k of CITY) o[k] = c[k];
  o.sim = Object.fromEntries(SIM.map(k => [k, (s as any)[k]]));
  for (const k of ['nodes', 'edges', 'lots', 'buildings', 'lines']) o[k] = [...c[k].values()];
  o.homes = [...s.c.homes.values()].map(h => [h.id, h.home, h.work, h.n, h.kids, h.edu, h.age, h.seed, Math.round(h.trip), h.mode]);
  o.load = [...s.t.load]; o.slow = [...s.t.slow];
  return structuredClone(o);
}
/** Ältere Stände hier schrittweise anheben. */
function migrate(d: SaveData): SaveData { if (!d || typeof d.v !== 'number' || !d.opt) throw new Error('Keine gültige Flutwerk-Datei'); if (d.v > SAVE_VERSION) throw new Error('Der Spielstand stammt aus einer neueren Version'); return d; }
export function load(raw: SaveData, traffic = true): Sim {
  const d = migrate(structuredClone(raw)), c = new City(d.opt, false) as any;
  for (const n of d.nodes) c.nodes.set(n.id, n);
  for (const e of d.edges) { c.edges.set(e.id, e); c.indexEdge(e); }
  for (const l of d.lots) { c.lots.set(l.id, l); c.lotGrid.add(l.id, l.x, l.z, 15); }
  for (const b of d.buildings) c.putBuilding(b);
  for (const l of d.lines) c.lines.set(l.id, l);
  for (const h of d.homes) c.homes.set(h[0], { id: h[0], home: h[1], work: h[2], n: h[3], kids: h[4], edu: h[5], age: h[6], seed: h[7], trip: h[8], mode: h[9] });
  for (const k of CITY) if (d[k] !== undefined) c[k] = d[k];
  c.topology(); c.rand.state = d.rand;
  const s = new Sim(c, traffic); Object.assign(s, d.sim); s.t.load = new Map(d.load); s.t.slow = new Map(d.slow); c.milestonesDone = Math.max(c.milestonesDone ?? 0, MILESTONES.filter(m => s.pop >= m.pop).length); s.refresh();
  return s;
}
