import { describe, expect, it } from 'vitest';
import { City, type Cmd } from '../src/sim/city';
import { Sim } from '../src/sim/sim';
import { load, save } from '../src/save/serialize';
import { hours, starter } from './town';

const opt = { seed: 11, kind: 'delta' as const, money: 70000, sandbox: false, name: 'Test' };
const line = (x1: number, z1: number, x2: number, z2: number, type: any = 'strasse'): Cmd => ({ t: 'road', a: { x: x1, z: z1 }, c: { x: (x1 + x2) / 2, z: (z1 + z2) / 2 }, b: { x: x2, z: z2 }, type });
const digest = (s: Sim) => JSON.stringify([s.pop, Math.round(s.c.money), s.c.buildings.size, s.c.homes.size, s.c.rand.state, s.happy.toFixed(6)]);

describe('Straßen', () => {
  it('teilt kreuzende Straßen in vier Arme', () => {
    const c = new City({ ...opt, sandbox: true }), x = c.terrain.entryX;
    expect(c.exec(line(x - 100, -640, x + 100, -640)).ok).toBe(true); expect(c.exec(line(x, -740, x, -560)).ok).toBe(true);
    expect([...c.deg.values()].filter(d => d === 4).length).toBe(1);
    for (const e of c.edges.values()) { expect(c.nodes.has(e.a)).toBe(true); expect(c.nodes.has(e.b)).toBe(true); expect(e.a).not.toBe(e.b); }
  });
  it('Rückgängig stellt Netz, Grundstücke und Geld exakt her', () => {
    const c = new City(opt), x = c.terrain.entryX, snap = () => JSON.stringify([[...c.nodes.keys()].sort(), [...c.edges.keys()].sort(), [...c.lots.values()].map(l => [l.id, l.edge, l.zone]).sort(), c.money]);
    c.exec(line(x, -740, x, -560)); c.exec({ t: 'zone', x, z: -620, r: 60, zone: 'R', hi: false, stroke: 1 }); const before = snap();
    expect(c.exec(line(x - 100, -640, x + 100, -640)).ok).toBe(true); expect(snap()).not.toBe(before); c.exec({ t: 'undo' }); expect(snap()).toBe(before);
  });
  it('findet Wege und meldet fehlende Verbindungen', () => {
    const s = starter(), e = [...s.c.edges.keys()], r = s.t.route(e[0], 5, e[e.length - 1], 5)!; expect(r.legs.length).toBeGreaterThan(1);
    for (let i = 0; i + 1 < r.legs.length; i++) { const a = s.c.edges.get(r.legs[i].e)!, b = s.c.edges.get(r.legs[i + 1].e)!; expect(r.legs[i].d > 0 ? a.b : a.a).toBe(r.legs[i + 1].d > 0 ? b.a : b.b); }
  });
  it('keine zwei Grundstücke überlappen', async () => {
    const { rectsOverlap } = await import('../src/sim/geom'), L = [...starter().c.lots.values()]; let n = 0; for (let i = 0; i < L.length; i++) for (let j = i + 1; j < L.length; j++) if (rectsOverlap(L[i], L[j], 1.2)) n++; expect(n).toBe(0);
  });
});
describe('Simulation', () => {
  it('eine versorgte Stadt wächst und schreibt schwarze Zahlen', () => { const s = starter(); hours(s, 24 * 8); expect(s.pop).toBeGreaterThan(120); expect(s.c.money).toBeGreaterThan(0); expect(s.happy).toBeGreaterThan(45); });
  it('ohne Strom entsteht nichts und der Berater sagt warum', () => { const s = starter(false); hours(s, 48); expect(s.pop).toBe(0); expect(s.problems().some(p => p.key === 'power')).toBe(true); });
  it('Buchhaltung geht auf', () => { const s = starter(); hours(s, 60); const m = s.c.money, st = s.c.stage, d = s.c.doneTasks.length; hours(s, 1); if (st === s.c.stage && d === s.c.doneTasks.length) expect(s.c.money - m).toBeCloseTo(s.net / 24, 4); });
  it('gleicher Startwert ergibt dieselbe Stadt', () => { const a = starter(), b = starter(); hours(a, 72); hours(b, 72); expect(digest(a)).toBe(digest(b)); });
  it('Speichern und Laden ändert den weiteren Verlauf nicht', () => { const a = starter(); hours(a, 72); const b = load(JSON.parse(JSON.stringify(save(a))), false); expect(digest(b)).toBe(digest(a)); hours(a, 24); hours(b, 24); expect(b.c.buildings.size).toBe(a.c.buildings.size); expect(b.pop).toBe(a.pop); });
  it('ein geschlossener Deich hält das Hinterland trocken', () => {
    const c = new City({ ...opt, sandbox: true }), s = new Sim(c, false), T = c.terrain; // künstliches flaches Land unter dem Sturmpegel
    for (let j = 100; j < 160; j++) for (let i = 100; i < 160; i++) T.h[j * 257 + i] = 1; const at = (i: number) => i * 8 - 1024; s.levelAt = () => 2.4; hours(s, 1); expect(s.isWet(at(130), at(130))).toBe(true);
    const a = at(110), b = at(150); for (const q of [[a, a, b, a], [b, a, b, b], [b, b, a, b], [a, b, a, a]]) expect(c.exec(line(q[0], q[1], q[2], q[3], 'deich')).ok).toBe(true); hours(s, 1); expect(s.isWet(at(130), at(130))).toBe(false); expect(s.isWet(at(104), at(130))).toBe(true);
  });
  it('Autos kommen an und stecken selten fest', () => { const s = starter(true, true); for (let i = 0; i < 50 * 24 * 4; i++) s.step(); expect(s.t.arrived).toBeGreaterThan(50); expect(s.t.lost).toBeLessThan(s.t.arrived * 0.05); });
});
