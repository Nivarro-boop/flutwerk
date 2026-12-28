// Bauautomat für Tests: legt ein Straßenraster an und reagiert auf den Bedarf wie ein ordentlicher Spieler.
import { City, type Cmd } from '../src/sim/city';
import { Sim } from '../src/sim/sim';
import { SVC, ZONES, type Zone } from '../src/data/buildings';

export const hours = (s: Sim, n: number) => { for (let i = 0; i < n * 50; i++) s.step(); };
const road = (x1: number, z1: number, x2: number, z2: number, type: any = 'strasse'): Cmd => ({ t: 'road', a: { x: x1, z: z1 }, c: { x: (x1 + x2) / 2, z: (z1 + z2) / 2 }, b: { x: x2, z: z2 }, type });
const failed = new WeakMap<Sim, Map<string, number>>();
export function put(s: Sim, key: string, far = 0) {
  let m = failed.get(s); if (!m) failed.set(s, (m = new Map())); if ((m.get(key) ?? -9) > s.c.day - 4) return false;
  const x = s.c.terrain.entryX;
  if (!SVC[key].shore) { const L = [...s.c.lots.values()].filter(l => !l.b).map(l => ({ x: l.x, z: l.z, d: Math.abs(Math.hypot(l.x - x, l.z + 640) - far) })).sort((a, b) => a.d - b.d); for (const l of L.slice(0, 400)) if (typeof s.c.spot(key, l.x, l.z) !== 'string') return s.c.exec({ t: 'place', key, x: l.x, z: l.z }).ok; }
  for (let r = 40 + far; r < 1400; r += 12) for (let a = 0; a < 36; a++) { const q = { t: 'place' as const, key, x: x + Math.cos(a / 5.73) * r, z: -640 + Math.abs(Math.sin(a / 5.73)) * r }; if (typeof s.c.spot(key, q.x, q.z) !== 'string') { const res = s.c.exec(q); if (res.ok || res.msg === 'Dafür fehlt Geld') return res.ok; } } m.set(key, s.c.day); return false;
}
export function starter(utilities = true, traffic = false) {
  const c = new City({ seed: 11, kind: 'delta', money: 70000, sandbox: false, name: 'Test' }), s = new Sim(c, traffic), x = c.terrain.entryX;
  c.exec(road(x, -740, x, -480)); for (const z of [-680, -610, -540]) c.exec(road(x, z, x + 285, z));
  if (utilities) { put(s, 'wind'); put(s, 'brunnen'); put(s, 'sicker', 60); }
  let k = 1; const zone = (z: Zone, x0: number, z0: number, r: number) => c.exec({ t: 'zone', x: x0, z: z0, r, zone: z, hi: false, stroke: k++ });
  zone('R', x + 110, -590, 85); zone('I', x + 250, -680, 60); zone('C', x + 30, -540, 40); return s;
}
export function grow(days: number, log?: (s: Sim, d: number) => void, traffic = false) {
  const s = starter(true, traffic), c = s.c, x = c.terrain.entryX; const tried = new Set<string>(), failed = new Map<string, number>(); let stroke = 1000; const has = (k: string) => [...c.buildings.values()].filter(b => b.k === k).length;
  for (let d = 0; d < days; d++) {
    for (let q = 0; q < 4; q++) {
      const S = s.sums, rich = (k: string) => c.unlocked(SVC[k].level) && c.money > SVC[k].cost * 1.15;
      if (S.power[0] < S.power[1] * 1.25 + 40) for (const k of ['gas', 'gezeiten', 'solar', 'wind']) if (rich(k) && put(s, k, k === 'gas' ? 500 : 0)) break;
      if (S.water[0] < S.water[1] * 1.25 + 40) for (const k of ['wasserwerk', 'brunnen']) if (rich(k) && put(s, k)) break;
      if (S.sewage[0] < S.sewage[1] * 1.2 + 20) for (const k of ['klaerwerk', 'sicker']) if (rich(k) && put(s, k, 150)) break;
      if (s.pop > 130 && S.garbage[0] < S.garbage[1] * 1.2 + 20) for (const k of ['recycling', 'deponie']) if (rich(k) && put(s, k, 260)) break;
      if (s.pop > 300 && s.net > 150) for (const k of ['kita', 'rettung', 'praxis', 'schule', 'wache', 'polizei', 'spiel']) if (has(k) < 1 + s.pop / 1400 && rich(k)) { put(s, k, has(k) * 120); break; }
      const free: Record<string, number> = { R: 0, C: 0, I: 0, O: 0 }, open = [...c.lots.values()].filter(l => { if (l.zone && !l.b) free[l.zone]++; return !l.zone; });
      for (const z of ['R', 'I', 'C', 'O'] as Zone[]) if (s.demand[z] > 0.15 && free[z] < 8 && c.unlocked(z === 'O' ? 3 : 0)) { const l = open.sort((a, b) => (z === 'I' ? b.x - a.x : a.x - b.x) + (Math.abs(a.z + 600) - Math.abs(b.z + 600)) * 0.3)[0]; const hi = c.unlocked(ZONES[z].hiLevel); if (l) c.exec({ t: 'zone', x: l.x, z: l.z, r: 45, zone: z, hi, stroke: stroke++ }); }
      if (open.length < 30 && c.money > 6000) {
        let made = 0; const at = (i: number, j: number) => [x + i * 95, -680 + j * 70] as const;
        for (let r = 1; r < 20 && made < 3; r++) for (let j = 0; j <= r && made < 3; j++) for (const i of [-r, r, ...(j === r ? Array.from({ length: 2 * r - 1 }, (_, k) => k - r + 1) : [])]) for (const [di, dj] of [[-Math.sign(i), 0], [0, -1]]) {
          const k = [i, j, di, dj].join(); if ((!di && !dj) || tried.has(k) || made >= 3 || j + dj < 0) continue; const [px, pz] = at(i, j), [qx, qz] = at(i + di, j + dj);
          if (c.terrain.height(px, pz) < 0.35 || !c.nearestEdge(qx, qz, 14)) continue; if (c.exec(road(qx, qz, px, pz, c.unlocked(2) && (i === 0 || j % 4 === 1) ? 'allee' : 'strasse')).ok) { tried.delete(k); made++; } else { const n = (failed.get(k) ?? 0) + 1; failed.set(k, n); if (n >= 3) tried.add(k); }
        }
      }
      hours(s, 6);
    }
    log?.(s, d);
  }
  return s;
}
