import { writeFileSync } from 'node:fs';
import { City } from '../src/sim/city';
import { Sim } from '../src/sim/sim';
import { save } from '../src/save/serialize';
import { hours, put } from './town';
import { SVC } from '../src/data/buildings';
SVC.wasserwerk.water = 20000; SVC.klaerwerk.sewage = 9000;
const t0 = Date.now(), c = new City({ seed: 11, kind: 'delta', money: 1e9, sandbox: true, name: 'Belastungstest' }), s = new Sim(c, false), x = c.terrain.entryX;
const road = (a: number, b: number, d: number, e: number, type: any) => c.exec({ t: 'road', a: { x: a, z: b }, c: { x: (a + d) / 2, z: (b + e) / 2 }, b: { x: d, z: e }, type });
c.exec({ t: 'road', a: { x, z: -740 }, c: { x, z: -700 }, b: { x, z: -660 }, type: 'allee' });
for (let i = -3; i <= 9; i++) for (let j = 0; j < 16; j++) road(x + i * 95, -660 + j * 70, x + i * 95, -590 + j * 70, i % 3 ? 'strasse' : 'allee');
for (let j = 0; j <= 16; j++) for (let i = -3; i < 9; i++) road(x + i * 95, -660 + j * 70, x + (i + 1) * 95, -660 + j * 70, j % 4 ? 'strasse' : 'allee');
for (const [k, n] of [['gas', 16], ['wasserwerk', 14], ['klaerwerk', 14], ['recycling', 10], ['klinik', 3], ['schule', 9], ['uni', 2], ['wache', 7], ['polizei', 7], ['park', 9]] as const) for (let i = 0; i < n; i++) if (!put(s, k, 100 + i * 60)) { put(s, k, i * 25); }
let st = 1; for (const l of [...c.lots.values()]) if (!l.zone) { const q = (l.x * 0.013 + l.z * 0.021) % 1, f = Math.abs(Math.sin(Math.floor((l.x - x) / 95) * 7.1 + Math.floor((l.z + 660) / 70) * 3.7)); void q; c.exec({ t: 'zone', x: l.x, z: l.z, r: 1, zone: f < 0.56 ? 'R' : f < 0.72 ? 'C' : f < 0.86 ? 'O' : 'I', hi: true, stroke: st++ }); }
for (let d = 0; d < 60 && Date.now() - t0 < 42000; d++) { hours(s, 12); for (const b of c.buildings.values()) if (b.lvl < 5 && 'RCIO'.includes(b.k)) b.lvl++; }
let h = 0; const a = performance.now(); hours(s, 10); h = (performance.now() - a) / 10;
console.log('pop', s.pop, 'geb', c.buildings.size, 'kanten', c.edges.size, 'haushalte', c.homes.size, 'ms/Stunde ohne Verkehr', h.toFixed(1), JSON.stringify(s.demand), s.blocked, JSON.stringify(s.sums), 'glück', s.happy | 0, s.problems().map(p => p.key + p.n).join(' '));
c.undoStack = []; writeFileSync('node_modules/.chk/big.json', JSON.stringify(save(s)));
(s as any).traffic = true; let mx = 0, worst = 0, T = performance.now(), n = 0; for (; n < 1500 && Date.now() - t0 < 56000; n++) { const q = performance.now(); s.step(); worst = Math.max(worst, performance.now() - q); mx = Math.max(mx, s.t.cars.length); } console.log('ticks', n, 'ms/tick', ((performance.now() - T) / n).toFixed(2), 'schlimmster', worst.toFixed(0), 'autos', mx, 'an', s.t.arrived, 'weg', s.t.lost, 'warte', s.t.queue.length);
