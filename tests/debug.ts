import { grow } from './town';
import { ROADS } from '../src/data/roads';
const t0 = Date.now(), s = grow(28), t = s.t; (s as any).traffic = true; const c = s.c;
const a = t.arrived; let mx = 0; const t1 = Date.now(); let n = 0; for (; n < 50 * 24 * 3 && Date.now() - t0 < 45000; n++) { s.step(); mx = Math.max(mx, t.cars.length); if (n % 600 === 599) console.log('h', n / 50, 'pop', s.pop, 'autos', t.cars.length, 'an', t.arrived - a, 'weg', t.lost, 'warte', t.queue.length, 'stau', s.stats().jam.toFixed(2)); }
console.log('ms/tick', (Date.now() - t1) / n, 'max autos', mx, Object.keys(ROADS).map(k => k + [...c.edges.values()].filter(e => e.type === k).length).join(' '));
