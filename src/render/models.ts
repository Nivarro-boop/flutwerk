import { deltaModels } from './deltaModels';
// Alle Gebäude, Bäume und Fahrzeuge kommen aus Blender. Die Fassung aus Grundkörpern hier ist der Ersatz, bis das Paket geladen ist
// (flutwerk_modelle.py mit flutwerk_haeuser.py und flutwerk_dienste.py → public/models/flutwerk.glb).
// +z ist die Straßenseite, y=0 der Boden.
import * as THREE from 'three';
import { rng } from '../sim/geom';
import { SVC } from '../data/buildings';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';

/** Oberflächenart je Eckpunkt: 0 matt, 1 Fensterraster, 2 leuchtet nachts, 3 Schaufenster, 4 Glasfassade, 5 Glas mit warmem Innenlicht */
export type Skin = 0 | 1 | 2 | 3 | 4 | 5;
export class Shape {
  p: number[] = []; n: number[] = []; c: number[] = []; f: number[] = [];
  private col = new THREE.Color();
  tri(a: number[], b: number[], c: number[], color: string, skin: Skin = 0, uv?: number[][]): this {
    const ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2], vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2], nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, l = Math.hypot(nx, ny, nz) || 1; this.col.set(color);
    [a, b, c].forEach((q, i) => { this.p.push(q[0], q[1], q[2]); this.n.push(nx / l, ny / l, nz / l); this.c.push(this.col.r, this.col.g, this.col.b); this.f.push(uv ? uv[i][0] : 0, uv ? uv[i][1] : 0, skin); }); return this;
  }
  quad(a: number[], b: number[], c: number[], d: number[], color: string, skin: Skin = 0, w = 0, h = 0): this { const u = [[0, 0], [w, 0], [w, h], [0, h]]; this.tri(a, b, c, color, skin, [u[0], u[1], u[2]]); return this.tri(a, c, d, color, skin, [u[0], u[2], u[3]]); }
  /** Quader mit Grundfläche w×d, Mitte (x,z), Unterkante y. */
  box(w: number, h: number, d: number, x: number, y: number, z: number, color: string, skin: Skin = 0, top = color, rot = 0) {
    const s = Math.sin(rot), k = Math.cos(rot), P = (lx: number, ly: number, lz: number) => [x + lx * k + lz * s, y + ly, z - lx * s + lz * k], a = w / 2, b = d / 2;
    this.quad(P(-a, 0, b), P(a, 0, b), P(a, h, b), P(-a, h, b), color, skin, w, h); this.quad(P(a, 0, -b), P(-a, 0, -b), P(-a, h, -b), P(a, h, -b), color, skin, w, h);
    this.quad(P(a, 0, b), P(a, 0, -b), P(a, h, -b), P(a, h, b), color, skin, d, h); this.quad(P(-a, 0, -b), P(-a, 0, b), P(-a, h, b), P(-a, h, -b), color, skin, d, h);
    this.quad(P(-a, h, b), P(a, h, b), P(a, h, -b), P(-a, h, -b), top, skin === 2 ? 2 : 0); return this;
  }
  /** Satteldach, First entlang x (oder z). */
  gable(w: number, h: number, d: number, x: number, y: number, z: number, roof: string, wall: string, along: 'x' | 'z' = 'x', over = 0.5) {
    const m = along === 'x', P = (u: number, v: number, t: number) => (m ? [x + u, y + v, z + t] : [x + t, y + v, z - u]), L = m ? w : d, D = m ? d : w, a = L / 2 + over, b = D / 2 + over;
    this.quad(P(-a, 0, b), P(a, 0, b), P(a, h, 0), P(-a, h, 0), roof); this.quad(P(a, 0, -b), P(-a, 0, -b), P(-a, h, 0), P(a, h, 0), roof);
    this.tri(P(L / 2, 0, D / 2), P(L / 2, 0, -D / 2), P(L / 2, h * 0.95, 0), wall); this.tri(P(-L / 2, 0, -D / 2), P(-L / 2, 0, D / 2), P(-L / 2, h * 0.95, 0), wall);
    this.quad(P(-a, 0, -b), P(a, 0, -b), P(a, 0, b), P(-a, 0, b), wall); return this;
  }
  /** Kegelstumpf bzw. Zylinder. */
  cyl(r0: number, r1: number, h: number, x: number, y: number, z: number, color: string, seg = 10, skin: Skin = 0, top = color) {
    for (let i = 0; i < seg; i++) { const a = (i / seg) * 6.2832, b = ((i + 1) / seg) * 6.2832, A = [Math.sin(a), Math.cos(a)], B = [Math.sin(b), Math.cos(b)], w = (6.28 * r0) / seg;
      const p = (r: number, q: number[], v: number) => [x + q[0] * r, y + v, z + q[1] * r]; this.quad(p(r0, A, 0), p(r0, B, 0), p(r1, B, h), p(r1, A, h), color, skin, w, h); if (r1 > 0.01) this.tri(p(r1, A, h), p(r1, B, h), [x, y + h, z], top, skin === 2 ? 2 : 0); } return this;
  }
  dome(r: number, x: number, y: number, z: number, color: string, k = 1, skin: Skin = 0, seg = 10) { for (let j = 0; j < 4; j++) { const a = (j / 4) * 1.5708, b = ((j + 1) / 4) * 1.5708; this.cyl(r * Math.cos(a), r * Math.cos(b), (Math.sin(b) - Math.sin(a)) * r * k, x, y + Math.sin(a) * r * k, z, color, seg, skin); } return this; }
  tree(x: number, z: number, s = 1, y = 0, color = '#5c8f4f') { this.cyl(0.22 * s, 0.16 * s, 1.6 * s, x, y, z, '#7a5a40', 5); this.cyl(1.5 * s, 1.1 * s, 1.3 * s, x, y + 1.3 * s, z, color, 6); this.cyl(1.1 * s, 0, 1.6 * s, x, y + 2.6 * s, z, color, 6); return this; }
  ground(w: number, d: number, color: string) { return this.box(w, 3.2, d, 0, -3, 0, '#9a948a', 0, color); }
  geo() { const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(this.p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(this.n, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(this.c, 3)); g.setAttribute('fx', new THREE.Float32BufferAttribute(this.f, 3)); g.computeBoundingSphere(); return g; }
}
const G = 0.2, LAWN = '#87a860', PAVE = '#b9b2a4';
const pick = <T,>(r: { next(): number }, a: T[]) => a[Math.floor(r.next() * a.length)];

function home(lvl: number, v: number) {
  const s = new Shape(), r = rng(lvl * 91 + v * 17 + 3), wall = pick(r, ['#efe3cf', '#e3c9a4', '#d9dcd2', '#c9d6d6', '#e8d3c4', '#b95f49'].slice(0, 6)), roof = pick(r, ['#a4503c', '#5b6670', '#7d5a48', '#3f5661']); s.ground(15, 23, LAWN);
  const w = v === 3 ? [5.6, 5.8, 6.2, 6.6, 7][lvl - 1] : v === 4 ? [9.5, 10, 10.5, 11, 11.5][lvl - 1] : v === 5 ? [7.4, 7.8, 8.2, 8.6, 9][lvl - 1] : [7, 8, 9, 10.5, 11.5][lvl - 1], d = v === 4 ? [8, 8.4, 8.8, 9.2, 9.6][lvl - 1] : [7, 8, 8.5, 9.5, 10][lvl - 1], h = v === 3 ? 5.9 : v === 4 ? 2.9 : [2.9, 3.1, 5.6, 5.8, 6][lvl - 1], x = v === 1 || v === 5 ? -1.4 : v === 2 ? 1.2 : v === 3 ? 0.8 : 0;
  s.box(w, h, d, x, G, -1.5, wall, 1);
  if (v !== 1 && lvl >= 2) s.box(w * 0.38, h * 0.72, 1.7, x + w * 0.16, G, d / 2 - 0.75, wall, 4, roof); // Erker
  if (v === 2 && lvl > 2) s.box(w + 0.6, 0.35, d + 0.6, x, G + h, -1.5, '#d8d2c4').box(w * 0.55, 2.6, d * 0.6, x - w * 0.15, G + h, -2.2, '#e9e4d8', 4);
  else { s.gable(w, 2.6 + lvl * 0.25, d, x, G + h, -1.5, roof, wall, v === 1 ? 'z' : 'x').box(0.8, 1.8, 0.8, x + w * 0.28, G + h + 1.6, -2.6, '#8c5a48');
    if (v !== 1 && lvl >= 3) { const dx = x - w * 0.22, dz = -1.5 + d * 0.2; s.box(1.3, 1.25, 1.6, dx, G + h + 0.85, dz, wall, 1).box(0.8, 0.9, 0.12, dx, G + h + 0.95, dz + 0.82, '#8fb0b5', 4); s.gable(1.7, 0.85, 1.9, dx, G + h + 1.45, dz, roof, wall, 'z'); } }
  if (lvl > 1 && v !== 5) s.box(3.2, 2.5, 5, x + (x > 0 ? -1 : 1) * (w / 2 + 1.6), G, 0, wall, 0, '#6d6a64'); if (lvl > 3) s.box(5, 0.25, 3, -x, G, -9, '#7fc4cf', 2);
  if (v === 3) s.box(2.3, 2.7, 1.1, x - w * 0.18, G, d / 2 - 1.0, wall, 4).box(2.6, 0.25, 1.4, x - w * 0.18, G + 2.7, d / 2 - 1.0, '#efe8da'); // Erker (Reihenhaus)
  if (v === 4) { for (const px of [-1.9, 1.9]) for (const pz of [-1.4, 1.4]) s.box(0.16, 2.4, 0.16, x + px, G, -1.5 - d / 2 - 2.6 + pz, '#8a6a48'); for (let i = 0; i < 6; i++) s.box(4.4, 0.12, 0.2, x, G + 2.45, -1.5 - d / 2 - 4 + i * 0.56, '#8a6a48'); } // Pergola (Bungalow)
  if (v === 5) { const wx = x + w / 2 + 1.9; s.box(4.4, h * 0.78, d * 0.72, wx, G, -0.9, wall, 1); s.gable(4.4, 1.8, d * 0.72, wx, G + h * 0.78, -0.9, roof, wall, 'z'); } // Seitenflügel (Winkelhaus)
  s.box(1.6, 0.06, 8, x, G, 7, PAVE).box(1.2, 2.1, 0.2, x, G, d / 2 - 1.45, '#6a4334');
  s.box(2.6, 0.16, 1.7, x, G + 2.35, d / 2 - 0.55, roof).cyl(0.07, 0.07, 2.3, x - 1.15, G, d / 2 + 0.15, '#6a4334', 6).cyl(0.07, 0.07, 2.3, x + 1.15, G, d / 2 + 0.15, '#6a4334', 6); // Vordach
  if (lvl >= 2) { const sc = pick(r, ['#2f8f83', '#b95f49', '#54774a']); s.box(0.55, 1.5, 0.1, x - w * 0.3, G + 0.9, d / 2 - 1.42, sc).box(0.55, 1.5, 0.1, x + w * 0.3, G + 0.9, d / 2 - 1.42, sc); } s.box(6, 0.8, 0.5, -4.4, G, 11, '#54774a').box(5, 0.8, 0.5, 4.8, G, 11, '#54774a'); s.tree(-5.6, 7, 0.9 + r.next() * 0.5).tree(5.4, -9, 1 + r.next() * 0.5); return s;
}
function flats(lvl: number, v: number, w: number) {
  const s = new Shape(), r = rng(lvl * 53 + v * 29 + w), wall = pick(r, ['#d8c3a5', '#c98a68', '#dfe0d8', '#a9b9b6', '#e6d2b0']), trim = pick(r, ['#f2ebdc', '#5b6670', '#c9b79a']), fl = [4, 6, 9, 13, 18][lvl - 1] + v, h = fl * 3.1; s.ground(w, 23, LAWN).box(w - 1, 0.1, 5, 0, G, 8.6, PAVE);
  const bw = w - 3.5; const balkon = (bx: number, fy: number, fz = 5) => { s.box(3.4, 0.18, 1.4, bx, fy - 0.09, fz + 0.7, trim).box(3.4, 0.9, 0.08, bx, fy - 0.05, fz + 1.35, '#8fb0b5', 4); };
  if (v === 0) { s.box(bw, h, 12, 0, G, -1, wall, 1, '#8e8a82').box(bw + 0.5, 0.6, 12.5, 0, G + h, -1, trim); for (let f = 1; f < fl; f++) for (let x = -bw / 2 + 3; x < bw / 2; x += 6) balkon(x, G + f * 3.1); }
  else if (v === 1) { s.box(bw, h * 0.6, 13, 0, G, -1.5, wall, 1, '#8aa06a').box(bw * 0.62, h * 0.4, 10, -bw * 0.12, G + h * 0.6, -2, trim, 1, '#8e8a82').box(bw * 0.62 + 0.5, 0.5, 10.5, -bw * 0.12, G + h, -2, trim).tree(bw * 0.36, 0, 0.7, G + h * 0.6); for (let f = 1; f < fl; f += 2) { const up = f * 3.1 >= h * 0.6; balkon(up ? -bw * 0.12 : (f % 4 < 2 ? -bw * 0.27 : bw * 0.27), G + f * 3.1, up ? 3 : 5); } }
  else { s.box(bw * 0.46, h, 13, -bw * 0.27, G, -1.5, wall, 1, '#8e8a82').box(bw * 0.46, h * 0.8, 11, bw * 0.27, G, -2, trim, 1, '#8aa06a').box(bw * 0.46 + 0.5, 0.5, 13.5, -bw * 0.27, G + h, -1.5, trim).box(bw * 0.1, h * 0.75, 6, 0, G, -2, '#8fb0b5', 4); for (let f = 1; f < fl; f += 2) balkon(-bw * 0.27, G + f * 3.1); }
  if (v !== 2) s.box(1.7, h * 0.96, 0.25, -bw / 2 + 1.0, G, 5.06, '#8fb0b5', 4); // verglastes Treppenhaus
  if (v !== 2) s.box(bw, 1.0, 0.14, 0, G + 0.4, 5.03, trim); // Sockelband
  { const ex = v === 2 ? -bw * 0.27 : 0; s.box(3.2, 2.7, 0.18, ex, G, 5.06, '#7fa3ab', 3).box(5, 0.25, 2.4, ex, G + 3.05, 6.1, trim).box(4.6, 0.18, 1.2, ex, G, 6.9, PAVE); } // Eingang
  s.box(4, 3, 3, bw * 0.1, G + h * (v === 1 ? 1 : v === 2 ? 0.8 : 1), -2, '#a39e94').box(2.2, 1.1, 2.2, -bw * 0.27, G + h * (v === 2 ? 1 : 1), -6, '#9aa0a0'); // Dachhaus + Klimagerät
  if (v === 0) s.cyl(1.3, 1.5, 2.2, bw * 0.32, G + h, -4, '#a39e94', 10).cyl(1.6, 0.15, 1.1, bw * 0.32, G + h + 2.2, -4, '#6d6a64', 10); // Wassertank
  s.tree(-w / 2 + 2, 9.4, 1.1).tree(w / 2 - 2, 9.4, 1.2).tree(w / 2 - 3, -9.5, 1.3); return s;
}
function shop(lvl: number, v: number) {
  const s = new Shape(), r = rng(lvl * 37 + v * 11 + 5), wall = pick(r, ['#d9b48a', '#a8bdc2', '#e4d8c3', '#b8735c']), sign = ['#d9562f', '#2f8f83', '#e0a82e'][v]; s.ground(15, 23, PAVE); const w = 9 + lvl, h = 3.6 + (lvl > 2 ? 3.2 : 0) + (lvl > 4 ? 3.2 : 0);
  s.box(w, 3.6, 13, 0, G, -1, wall, 3); if (h > 4) s.box(w, h - 3.6, 13, 0, G + 3.6, -1, wall, 1, '#8e8a82'); s.box(w + 0.4, 0.5, 13.4, 0, G + h, -1, '#efe8da'); s.box(w * 0.7, 1.1, 0.3, 0, G + 3.4, 5.8, sign, 2);
  for (let i = 0; i < 5; i++) s.box(w / 5, 0.18, 1.8, -w / 2 + (i + 0.5) * (w / 5), G + 2.8, 6.4, i % 2 ? '#f4eee0' : sign);
  { const aw = w * 0.86; s.quad([-aw / 2, G + 3.62, 5.45], [aw / 2, G + 3.62, 5.45], [aw / 2, G + 3.02, 7.55], [-aw / 2, G + 3.02, 7.55], sign); s.quad([aw / 2, G + 3.0, 7.55], [-aw / 2, G + 3.0, 7.55], [-aw / 2, G + 3.6, 5.45], [aw / 2, G + 3.6, 5.45], '#e8e2d4'); s.box(aw, 0.42, 0.1, 0, G + 2.82, 7.55, sign); } if (v === 0) s.box(3, 1.4, 2.4, 2, G + h + 0.5, -3, '#9aa0a0'); if (v === 1) for (const x of [-4, 0, 4]) s.cyl(1.1, 1.1, 0.1, x, G + 0.8, 9, '#f4eee0', 8).cyl(1.5, 0, 0.7, x, G + 2.1, 9, sign, 8); if (v === 2) s.tree(-5.5, 9.5, 1).tree(5.5, 9.5, 1); return s;
}
function mall(lvl: number, v: number, w: number) {
  const s = new Shape(), sign = ['#d9562f', '#2f8f83', '#e0a82e'][v], fl = [3, 4, 6, 8, 11][lvl - 1], h = fl * 3.4, wall = ['#d5cbb8', '#9fb3b8', '#c7a58a'][v]; s.ground(w, 23, PAVE); const bw = w - 2.5;
  s.box(bw, 4.2, 16, 0, G, -1.5, '#e9e1d0', 3).box(bw * (v === 1 ? 0.7 : 0.92), h - 4.2, 13, v === 1 ? -bw * 0.12 : 0, G + 4.2, -2.5, wall, v === 2 ? 1 : 4, '#7f8a86').box(bw * 0.5, 2, 0.5, 0, G + 4.4, 6.7, sign, 2).box(1, h * 0.45, 0.6, bw * 0.4, G + h * 0.4, 4.6, sign, 2); s.box(5, 2, 4, -2, G + h, -3, '#9aa0a0').tree(-w / 2 + 2, 9.8, 0.9).tree(w / 2 - 2, 9.8, 0.9);
  { const fx = v === 1 ? -bw * 0.12 : 0, fw = bw * (v === 1 ? 0.62 : 0.88); s.gable(fw * 0.45, 1.7, 5.5, fx, G + h, -2.5, '#8fb0b5', wall, 'x'); for (let i = 0; i < 5; i++) s.box(0.4, h * 0.82, 0.35, fx - fw * 0.36 + i * fw * 0.18, G + h * 0.1, 4.15, '#efe8da'); } return s;
}
function plant(lvl: number, v: number, w: number, hi: boolean) {
  const s = new Shape(), wall = ['#b9a27f', '#8f9ea1', '#b0705a'][v], h = (hi ? 8 : 5) + lvl * 0.8, bw = w - 2.5; s.ground(w, 23, '#a29b8d'); s.box(bw, h, 14, 0, G, -2.5, wall, lvl > 3 ? 1 : 0, '#78756d');
  if (v === 0) { const k = 3, bwid = bw / k; for (let i = 0; i < k; i++) { const x0 = -bw / 2 + i * bwid, x1 = x0 + bwid; s.quad([x0, G + h, 4.4], [x1, G + h + 2.1, 4.4], [x1, G + h + 2.1, -9.4], [x0, G + h, -9.4], '#a8c4cc', 5); s.quad([x0, G + h, -9.4], [x0, G + h, 4.4], [x0, G + h + 2.1, 4.4], [x0, G + h + 2.1, -9.4], wall); s.quad([x1, G + h + 2.1, -9.4], [x1, G + h + 2.1, 4.4], [x1, G + h - 0.2, 4.4], [x1, G + h - 0.2, -9.4], '#6f7a7c'); } }
  if (v === 1) { s.cyl(2.2, 2.2, h + 4, -bw / 2 + 3, G, -7, '#c9c6bb', 12, 0, '#8e8a82').cyl(2.45, 0.5, 1.8, -bw / 2 + 3, G + h + 4, -7, '#8e8a82', 12).cyl(2.2, 2.2, h + 3, -bw / 2 + 7.8, G, -7, '#c9c6bb', 12, 0, '#8e8a82').cyl(2.45, 0.5, 1.8, -bw / 2 + 7.8, G + h + 3, -7, '#8e8a82', 12); }
  if (v === 2 || hi) { const cxp = bw / 2 - 2.5, ch = h + 9; for (let i = 0; i < 5; i++) s.cyl(1.1 - i * 0.07, 1.03 - i * 0.07, ch / 5, cxp, G + i * ch / 5, -7.5, i % 2 ? '#efe8da' : '#b95f49', 10); }
  s.box(3.4, 3.4, 0.3, -bw * 0.25, G, 4.6, '#5d6a6e').box(3.4, 3.4, 0.3, bw * 0.2, G, 4.6, '#5d6a6e').box(bw * 0.92, 0.5, 0.5, 0, G + 2.1, 4.85, '#8e8a82').box(7.5, 0.18, 2.6, -bw * 0.25, G + 3.8, 5.7, '#5d6a6e'); s.box(2.4, 1.3, 2.4, -4, G, 9, '#c98b3f').box(2.4, 1.3, 2.4, -1.4, G, 9.4, '#8a6a48').box(2.4, 1.3, 2.4, -3, G + 1.3, 9, '#5b8388'); return s;
}
function office(lvl: number, v: number, w: number, hi: boolean) {
  const s = new Shape(), fl = hi ? [7, 11, 16, 23, 32][lvl - 1] + v * 2 : 2 + lvl, h = fl * 3.5, g = ['#7fa3ab', '#8fa596', '#a99b86'][v], bw = w - 3.5, d = 13; s.ground(w, 23, PAVE);
  if (!hi) { s.box(bw, h, d, 0, G, -1.5, g, v === 2 ? 1 : 4, '#8aa06a').box(bw + 0.5, 0.5, d + 0.5, 0, G + h, -1.5, '#efe8da').box(4, 0.3, 3, 0, G + 3.2, 6, '#efe8da'); }
  else if (v === 0) { s.box(bw, h * 0.7, d, 0, G, -1.5, g, 4, '#8aa06a').box(bw * 0.7, h * 0.3, d * 0.75, 0, G + h * 0.7, -1.5, g, 4, '#7f8a86').cyl(0.2, 0.05, 9, 0, G + h, -1.5, '#d7d2c6', 5); }
  else if (v === 1) { const r = Math.min(bw, d) / 2; if (w > 20) s.box(bw, 7, d, 0, G, -1.5, '#e4ddcf', 3, '#8aa06a'); s.cyl(r, r * 0.8, h, 0, G, -1.5, g, 14, 4, '#7f8a86').cyl(r * 0.84, r * 0.84, 0.8, 0, G + h, -1.5, '#efe8da', 14); }
  else { const n = 4; for (let i = 0; i < n; i++) s.box(bw * (1 - i * 0.14), h / n, d * (1 - i * 0.1), i % 2 ? 0.8 : -0.8, G + (h / n) * i, -1.5, i % 2 ? '#d9cfbd' : g, i % 2 ? 1 : 4, '#8aa06a'); }
  s.box(v === 1 && hi ? 3.2 : 4.6, 3, 0.25, 0, G + 1.5, 5.06, '#7fa3ab', 3).box(6.4, 0.22, 2.8, 0, G + 3.35, 6.3, '#d7d2c6');
  if (v === 2 && hi) for (let i = 0; i < 4; i++) s.box(bw * (1 - i * 0.14) * 0.5, 0.7, 0.45, (i % 2 ? 0.8 : -0.8) - bw * 0.18, G + (h / 4) * (i + 1) - 0.35, -1.5 + d * (1 - i * 0.1) / 2 + 0.1, '#5c8f4f');
  if (hi && v !== 0) s.box(0.6, 0.6, 0.6, 0, G + h + 1.9, -1.5, '#d9562f', 2).cyl(0.09, 0.05, 2.4, 0, G + h, -1.5, '#d7d2c6', 6);
  s.tree(-w / 2 + 2, 9.6, 1).tree(w / 2 - 2, 9.6, 1); return s;
}

const svc: Record<string, (s: Shape) => void> = {
  ...deltaModels,
  wind: s => { s.cyl(0.9, 0.45, 26, 0, G, 0, '#f1ede4', 9).box(1.4, 1.4, 3, 0, 25.6, 0.6, '#e4e0d6'); },
  solar: s => { for (let j = 0; j < 4; j++) for (let i = 0; i < 6; i++) { const x = -19 + i * 7.6, z = -11 + j * 7; s.quad([x - 3, 0.9, z + 2], [x + 3, 0.9, z + 2], [x + 3, 3, z - 1.6], [x - 3, 3, z - 1.6], '#33566e', 4); s.quad([x + 3, 0.85, z + 2], [x - 3, 0.85, z + 2], [x - 3, 2.95, z - 1.6], [x + 3, 2.95, z - 1.6], '#b9b2a4').box(0.3, 1.6, 0.3, x, G, z, '#8e8a82'); } },
  gezeiten: s => { s.box(28, 4, 10, 0, G, 3, '#cfc8b8', 1, '#5f7f86'); for (const x of [-9, 0, 9]) s.cyl(3.4, 3.4, 7, x, G - 1, -6, '#2f8f83', 14, 0, '#e8e2d4').cyl(1.2, 0.8, 3, x, 6, -6, '#f0562f', 10); s.box(30, 0.6, 1.2, 0, 6.5, -6, '#efe8da'); },
  gas: s => { s.box(24, 11, 18, -9, G, -4, '#b7aa94', 1, '#77736b').box(14, 7, 14, 12, G, -6, '#8f9ea1', 0, '#6f7a7c'); for (const x of [6, 14]) s.cyl(1.6, 1.2, 27, x, G, 8, '#d8d2c4', 12).cyl(1.3, 1.25, 2, x, 23, 8, '#d9562f', 12); s.cyl(4.6, 3.3, 6, -14, G, 12, '#e4ddcf', 14).cyl(3.45, 3.45, 0.9, -14, G + 6, 12, '#b9b2a4', 14); },
  brunnen: s => { s.cyl(2.2, 2.2, 1.4, 0, G, 0, '#b9ad98', 10, 0, '#3f8a96').box(0.3, 3, 0.3, -1.9, G, 0, '#6a4f3a').box(0.3, 3, 0.3, 1.9, G, 0, '#6a4f3a').gable(4.6, 1.4, 3, 0, 3.2, 0, '#2f8f83', '#6a4f3a').tree(-5, -5, 1.1).tree(5, -4, 1.2); },
  wasserwerk: s => { s.box(16, 6, 11, -6, G, 5, '#dccfb6', 1, '#5b6670').cyl(4, 4, 3, 9, 14, 6, '#4f97a3', 14).cyl(4.2, 0, 2.4, 9, 17, 6, '#e8e2d4', 14); for (const [a, b] of [[7, 4], [11, 4], [7, 8], [11, 8]]) s.box(0.5, 14, 0.5, a, G, b, '#8e8a82'); for (const x of [-9, 1, 11]) s.cyl(4, 4, 1.5, x, G, -8, '#c9c2b2', 14, 0, '#4f97a3'); },
  sicker: s => { s.cyl(9, 9, 0.7, -4, G, 0, '#8e8a72', 12, 0, '#5d7f6a').cyl(4.2, 4.2, 0.9, 9, G, 0, '#b9b2a4', 12, 0, '#6d8a72'); for (let i = 0; i < 9; i++) s.cyl(0.3, 0.05, 2.4, -4 + Math.cos(i) * 9.4, G, Math.sin(i) * 9.4, '#6d8f4c', 4); },
  klaerwerk: s => { for (const [x, z] of [[-15, -5], [-2, -5], [11, -5]]) s.cyl(5.6, 5.6, 2, x, G, z, '#c9c2b2', 16, 0, '#4d7f80').box(10, 0.3, 0.8, x, 2.4, z, '#e8e2d4'); s.box(18, 5, 7, -8, G, 9, '#dccfb6', 1, '#5b6670').dome(4.5, 14, G, 9, '#e4ddcf', 1.2); },
  pumpwerk: s => { s.box(9, 5, 8, 0, G, -1, '#b95f49', 1).gable(9, 2.4, 8, 0, G + 5, -1, '#3f5661', '#b95f49').cyl(0.7, 0.7, 6, 5.6, G, -4, '#2f8f83', 8).cyl(0.7, 0.7, 6, -5.6, G, -4, '#2f8f83', 8); },
  deponie: s => { s.cyl(12, 5, 6, -7, G, -1, '#8b7f66', 9).cyl(8, 3, 4, 10, G, -5, '#9c8b6b', 8).box(8, 4, 6, 15, G, 9, '#c98b3f', 0, '#5b6670').box(3, 1.4, 5, 0, G, 11, '#e0a82e'); },
  recycling: s => { s.box(26, 8, 16, -7, G, -4, '#7ea08a', 0, '#5b7a68').box(26.2, 1.4, 16.2, -7, 6, -4, '#e8e2d4'); ['#d9562f', '#2f8f83', '#e0a82e', '#5b8fd0'].forEach((c, i) => s.box(4, 2.6, 6, 10 + (i % 2) * 5, G, -8 + Math.floor(i / 2) * 8, c)); },
  wache: s => { s.box(24, 6, 13, -2, G, -3, '#c4513a', 1, '#6a6a68'); for (const x of [-10, -3.5, 3]) s.box(5, 4.4, 0.3, x, G, 3.6, '#f1ede4'); s.box(5, 14, 5, 11.5, G, -5, '#c4513a', 0, '#f1ede4').box(5.6, 0.8, 5.6, 11.5, 14, -5, '#f1ede4').box(20, 0.5, 0.4, -3.5, 5.2, 3.7, '#f7d774', 2); },
  polizei: s => { s.box(18, 8, 12, 0, G, -2, '#dfe0d8', 1, '#5b6670').box(18.4, 1, 12.4, 0, 3.4, -2, '#2f5f88').box(6, 3.4, 3, 0, G, 5, '#2f5f88', 3).cyl(0.15, 0.1, 9, 7, 8, -4, '#d7d2c6', 5).box(1.2, 0.5, 0.6, 0, 8.4, 3, '#6fb2ff', 2); },
  praxis: s => { s.box(17, 7, 11, 0, G, -2, '#f1ede4', 1, '#8aa06a').box(3.6, 1.2, 0.3, 5, 5, 3.7, '#3f9b6c', 2).box(1.2, 3.6, 0.3, 5, 3.8, 3.7, '#3f9b6c', 2).box(7, 0.4, 3, -3, 3.2, 5, '#3f9b6c').tree(-9, 8, 1).tree(9, 8, 1); },
  klinik: s => { s.box(40, 12, 12, 0, G, -8, '#f1ede4', 1, '#8aa06a').box(12, 24, 14, -10, G, -6, '#dfe6e4', 1, '#8e8a82').box(12, 8, 18, 14, G, 5, '#f1ede4', 1, '#77736b').cyl(5, 5, 0.4, 14, 8.2, 5, '#5b6670', 16).box(1, 0.1, 5, 12.5, 8.7, 5, '#f7f3e8', 2).box(1, 0.1, 5, 15.5, 8.7, 5, '#f7f3e8', 2).box(3, 0.1, 1, 14, 8.7, 5, '#f7f3e8', 2).box(6, 2, 0.4, -10, 20, 1.2, '#3f9b6c', 2).box(2, 6, 0.4, -10, 18, 1.2, '#3f9b6c', 2); },
  schule: s => { s.box(30, 7, 9, -3, G, -6, '#e3b77c', 1).gable(30, 3, 9, -3, 7.2, -6, '#a4503c', '#e3b77c').box(8, 7, 12, 13, G, -2, '#d9a566', 1).gable(8, 3, 12, 13, 7.2, -2, '#a4503c', '#d9a566', 'z').box(16, 0.1, 8, -8, G, 5, '#c98f70').box(3, 3, 3, -3, 10, -6, '#f1ede4').cyl(2.2, 0, 3, -3, 13, -6, '#3f5661', 4).tree(-17, 8, 1.2).tree(4, 9, 1.2); },
  uni: s => { s.box(42, 10, 10, 0, G, -15, '#dccfb6', 1, '#5b6670').box(10, 10, 26, -16, G, 3, '#dccfb6', 1, '#8aa06a').box(10, 10, 26, 16, G, 3, '#dccfb6', 1, '#8aa06a').box(14, 13, 12, 0, G, -13, '#efe6d4', 1).dome(6.5, 0, 13.2, -13, '#2f8f83', 1.1); for (let x = -5; x <= 5; x += 2.5) s.cyl(0.5, 0.45, 9, x, G, -6, '#f4eee0', 8); s.box(13, 1.4, 3, 0, 9.2, -6, '#f4eee0').tree(-6, 6, 1.6).tree(6, 8, 1.7).tree(0, 14, 1.4); },
  anleger: s => { s.box(9, 4, 7, 0, G, 5, '#f1ede4', 3).gable(10, 2, 8, 0, 4.2, 5, '#2e86ab', '#f1ede4').box(3, 0.5, 22, 0, 1.2, -12, '#9a7a56'); for (const z of [-6, -13, -21]) for (const x of [-1.8, 1.8]) s.cyl(0.3, 0.3, 7, x, -4, z, '#6a4f3a', 6); s.cyl(0.8, 0.8, 0.9, 0, 1.7, -22, '#f0562f', 8); },
  hafen: s => { s.box(20, 9, 14, -12, G, 10, '#8f9ea1', 0, '#5f6d70'); const c = ['#d9562f', '#2f8f83', '#e0a82e', '#3d6f9e', '#b9b2a4']; for (let i = 0; i < 14; i++) s.box(6, 2.6, 2.6, 6 + (i % 2) * 7, G + Math.floor(i / 6) * 2.6, 18 - (i % 6) * 5, c[(i * 3) % 5]); for (const x of [-14, 8]) { s.box(1, 20, 1, x - 4, G, -14, '#f0562f').box(1, 20, 1, x + 4, G, -14, '#f0562f').box(10, 1.4, 1.4, x, 19, -14, '#f0562f').box(1.4, 1.2, 34, x, 20.4, -20, '#f0562f').box(0.3, 9, 0.3, x, 11, -32, '#5b6670'); } },
  platz: s => { s.box(12, 0.1, 12, 0, G, 0, '#d3c8b2').cyl(2.6, 2.8, 0.8, 0, G, 0, '#c2b69e', 12, 0, '#5aa3ae').cyl(0.4, 0.3, 2, 0, G, 0, '#c2b69e', 8); for (const [x, z] of [[-5.5, -5.5], [5.5, -5.5], [-5.5, 5.5], [5.5, 5.5]]) s.tree(x, z, 1.1); s.box(3, 0.5, 0.8, 0, G, 5, '#8a6a48').box(3, 0.5, 0.8, 0, G, -5, '#8a6a48'); },
  spiel: s => { s.box(12, 0.12, 9, -6, G, 1, '#e0c98f').box(0.3, 3, 0.3, -9, G, 0, '#d9562f').box(0.3, 3, 0.3, -4, G, 0, '#d9562f').box(5.4, 0.3, 0.3, -6.5, 3.1, 0, '#d9562f').cyl(1.6, 1.6, 2.4, 3, G, 3, '#e0a82e', 6).cyl(2, 0, 1.6, 3, 2.6, 3, '#2f8f83', 6).tree(11, -7, 1.6).tree(12, 5, 1.4).tree(-13, -8, 1.5).tree(3, -8, 1.3); },
  park: s => { s.cyl(9, 9.6, 0.25, -7, G, 5, '#c9bd9c', 14, 0, '#4f97a3').box(2.2, 0.1, 46, 9, G, 0, '#d3c8b2').box(46, 0.1, 2.2, 0, G, -11, '#d3c8b2').cyl(3, 3, 0.5, 9, G, -11, '#e8e2d4', 8).cyl(3.4, 0, 2, 9, 4, -11, '#2f8f83', 8); for (let i = 0; i < 6; i++) s.cyl(0.14, 0.14, 3.6, 9 + Math.cos(i * 1.047) * 2.6, 0.6, -11 + Math.sin(i * 1.047) * 2.6, '#f4eee0', 5); const r = rng(8); for (let i = 0; i < 22; i++) { const x = r.next() * 44 - 22, z = r.next() * 44 - 22; if (Math.hypot(x + 7, z - 5) > 11 && Math.abs(x - 9) > 2.4 && Math.abs(z + 11) > 2.4) s.tree(x, z, 1.1 + r.next() * 0.9, 0, pick(r, ['#5c8f4f', '#78a052', '#4c7f56'])); } },
  markt: s => { s.box(30, 0.1, 30, 0, G, 0, '#cbb796'); ['#d9562f', '#2f8f83', '#e0a82e', '#7a5cc2', '#3d6f9e', '#d64580'].forEach((c, i) => { const x = -9 + (i % 3) * 9, z = i < 3 ? -6 : 7; s.box(5, 1, 3, x, G, z, '#9a7a56').gable(6, 1.3, 4.4, x, 2.8, z, c, '#f4eee0'); for (const a of [-2.4, 2.4]) s.box(0.2, 2.8, 0.2, x + a, G, z + 1.8, '#f4eee0'); }); s.tree(-13, 13, 1.2).tree(13, -13, 1.2); },
  sperrwerk: s => { for (const x of [-18, -6, 6, 18]) s.box(3.4, 17, 13, x, G - 3, -3, '#d8d2c4', 0, '#5b6670').gable(4, 2.4, 13, x, 14.2, -3, '#2f8f83', '#d8d2c4', 'z'); for (const x of [-12, 0, 12]) s.cyl(3.2, 3.2, 1.4, x, 6, -3, '#f0562f', 14).box(8.6, 8, 1.2, x, G - 1, -3, '#5f8f98'); s.box(46, 1.2, 4, 0, 11, 2, '#efe8da'); },
  leuchtturm: s => { s.cyl(8, 9, 3, 0, G, 0, '#9a948a', 12); for (let i = 0; i < 6; i++) s.cyl(4.6 - i * 0.45, 4.15 - i * 0.45, 6.5, 0, 3 + i * 6.5, 0, i % 2 ? '#f1ede4' : '#e8a13c', 14, 1); s.cyl(3.4, 3.4, 0.7, 0, 42, 0, '#3f5661', 14).cyl(1.9, 1.9, 4, 0, 42.7, 0, '#fff0b8', 12, 2).dome(2.5, 0, 46.7, 0, '#2f8f83'); },
  oper: s => { s.cyl(21, 22, 1.6, 0, G, 0, '#d3c8b2', 20); for (let i = 0; i < 5; i++) { const a = -0.9 + i * 0.45, q = 17 - Math.abs(i - 2) * 2.6; for (let j = 0; j < 7; j++) { const t0 = j / 7, t1 = (j + 1) / 7, P = (t: number, w: number) => [Math.sin(a) * (4 + 14 * t) + Math.cos(a) * w * (1 - t * 0.55), 1.8 + Math.sin(t * 2.5) * q, 9 - Math.cos(a) * (2 + 19 * t) - Math.sin(-a) * w * 0.4]; s.quad(P(t0, -4), P(t0, 4), P(t1, 4), P(t1, -4), i % 2 ? '#f6efe0' : '#f1d8c4').quad(P(t0, 4), P(t0, -4), P(t1, -4), P(t1, 4), '#d9a98c'); } } s.box(16, 5, 8, 0, 1.8, 8, '#7fa3ab', 4, '#efe8da'); },
  gaerten: s => { for (let i = 0; i < 6; i++) { const r = 19 - i * 2.6, y = i * 6.4; s.cyl(r * 0.6, r * 0.6, 6.4, 0, y, 0, '#e4d8c0', 12, 1).cyl(r, r * 0.96, 1.2, 0, y + 5.2, 0, '#cbbfa5', 14, 0, '#7da45a'); for (let k = 0; k < 8 - i; k++) { const a = k * (6.283 / (8 - i)) + i; s.tree(Math.cos(a) * r * 0.8, Math.sin(a) * r * 0.8, 1.2, y + 6.4, k % 2 ? '#5c8f4f' : '#86ad5a'); } } s.dome(4, 0, 38.4, 0, '#8fc4c9', 1.2, 4); },
  mondkraft: s => { s.cyl(20, 21, 4, 0, G, 0, '#c9c2b2', 20, 0, '#4f97a3'); for (let i = 0; i < 24; i++) { const a = -2.2 + (i / 23) * 4.4, w = 1 + Math.cos(a * 0.7) * 2.6, x = Math.sin(a) * 15, y = 20 - Math.cos(a) * 15; s.box(4, w * 2, w * 1.6, x, y, 0, '#f3e6bf', 2); } s.box(10, 7, 9, 0, 4, 0, '#dfe0d8', 1, '#5b6670'); },
};
/** Schlüssel → Geometrie, erst beim ersten Gebrauch gebaut. */
const cache = new Map<string, THREE.BufferGeometry>();
export const modelKey = (b: { k: string; hi: boolean; lvl: number; v: number; w: number }) => (SVC[b.k] ? b.k : `${b.k}${b.hi ? 1 : 0}${b.lvl}${b.v % (b.k === 'R' && !b.hi ? 6 : 3)}${b.w > 20 ? 'w' : ''}`);
const blender = new Map<string, THREE.BufferGeometry>();
/** Lädt die Blender-Modelle. Objektname = Modellschlüssel, Materialname s0…s5 = Oberflächenart, UV in Metern. */
export async function loadModels(url = 'models/flutwerk.glb') {
  const { scene } = await new GLTFLoader().loadAsync(url);
  registerModels(scene);
}
export function registerModels(scene: THREE.Group) {
  for (const o of scene.children) {
    const p: number[] = [], n: number[] = [], c: number[] = [], f: number[] = [], idx: number[] = [];
    o.traverse(q => {
      const m = q as THREE.Mesh; if (!m.isMesh) return; const a = m.geometry.attributes, base = p.length / 3, skin = Number(/^s(\d)/.exec((m.material as THREE.Material).name)?.[1] ?? 0);
      for (let i = 0; i < a.position.count; i++) { p.push(a.position.getX(i), a.position.getY(i), a.position.getZ(i)); n.push(a.normal.getX(i), a.normal.getY(i), a.normal.getZ(i)); if (a.color) c.push(a.color.getX(i), a.color.getY(i), a.color.getZ(i)); else c.push(1, 1, 1); f.push(a.uv ? a.uv.getX(i) : 0, a.uv ? 1 - a.uv.getY(i) : 0, skin); }
      const ix = m.geometry.index; for (let i = 0; i < (ix ? ix.count : a.position.count); i++) idx.push(base + (ix ? ix.getX(i) : i)); m.geometry.dispose();
    });
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(n, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3)); g.setAttribute('fx', new THREE.Float32BufferAttribute(f, 3)); g.setIndex(idx); g.computeBoundingSphere(); blender.set(o.name, g);
  }
}
export const lifeGeo = (k: string) => blender.get(k);
/** Blender-Geometrien freigeben (Qualitätsstufe „Sparsam" nutzt die Code-Modelle). */
export const unloadModels = () => { for (const g of blender.values()) g.dispose(); blender.clear(); };
export const lampGeo = () => blender.get('laterne');
export function model(b: { k: string; hi: boolean; lvl: number; v: number; w: number }) {
  const key = modelKey(b); let g = blender.get(key) ?? cache.get(key); if (g) return g; const v = b.v % (b.k === 'R' && !b.hi ? 6 : 3), w = b.w > 20 ? 31 : 15; let s: Shape;
  if (SVC[b.k]) { s = new Shape(); const d = SVC[b.k]; s.ground(d.w - 0.6, d.d - 0.6, d.group === 'parks' || ['brunnen', 'wind', 'solar', 'sicker'].includes(b.k) ? LAWN : PAVE); svc[b.k](s); }
  else s = b.k === 'R' ? (b.hi ? flats(b.lvl, v, w) : home(b.lvl, v)) : b.k === 'C' ? (b.hi ? mall(b.lvl, v, w) : shop(b.lvl, v)) : b.k === 'I' ? plant(b.lvl, v, w, b.hi) : office(b.lvl, v, w, b.hi);
  g = s.geo(); cache.set(key, g); return g;
}
export function rotorGeo() { const g = blender.get('rotor'); if (g) return g; const s = new Shape(); s.cyl(0.6, 0.3, 0.8, 0, -0.4, 0, '#e4e0d6', 8); for (let i = 0; i < 3; i++) { const a = i * 2.0944, c = Math.cos(a), n = Math.sin(a), P = (r: number, w: number, z: number) => [c * r - n * w, n * r + c * w, z]; s.quad(P(0.5, -0.6, 0.2), P(11, -0.15, 0.1), P(11, 0.15, 0.1), P(0.5, 0.6, 0.1), '#f7f4ec').quad(P(0.5, 0.6, 0.1), P(11, 0.15, 0), P(11, -0.15, 0), P(0.5, -0.6, 0.1), '#e4e0d6'); s.quad(P(10.1, -0.5, 0.12), P(11, -0.32, 0.12), P(11, 0.32, 0.12), P(10.1, 0.5, 0.12), '#d9562f'); } return s.geo(); }
export function vehicleGeos() {
  const wheels = (s: Shape, l: number, w: number) => { for (const z of [-l * 0.32, l * 0.32]) for (const x of [-w / 2, w / 2]) s.box(0.35, 0.7, 0.8, x, 0, z, '#26292b'); return s; }, lamps = (s: Shape, l: number, w: number, y: number) => s.box(w * 0.8, 0.25, 0.1, 0, y, l / 2, '#fff3cf', 2).box(w * 0.8, 0.22, 0.1, 0, y, -l / 2, '#ff4a33', 2);
  const car = lamps(wheels(new Shape(), 4.2, 1.7), 4.2, 1.8, 0.7).box(1.8, 0.75, 4.2, 0, 0.35, 0, '#ffffff').box(1.55, 0.65, 2.2, 0, 1.1, -0.2, '#33444c', 0, '#ffffff');
  const truck = lamps(wheels(new Shape(), 8, 2.2), 8, 2.3, 0.9).box(2.3, 2, 2, 0, 0.5, 2.9, '#ffffff').box(2.4, 2.6, 5.6, 0, 0.7, -1.1, '#e8e2d4').box(2.1, 0.8, 0.1, 0, 1.6, 3.95, '#33444c'); for (let i = 0; i < 4; i++) truck.box(2.44, 1.7, 0.16, 0, 0.75, -3.4 + i * 1.5, '#cfc8b8');
  const bus = lamps(wheels(new Shape(), 10.5, 2.4), 10.5, 2.4, 0.8).box(2.5, 2.6, 10.5, 0, 0.45, 0, '#ffffff', 0, '#f4eee0').box(2.56, 1, 9.6, 0, 1.5, 0, '#33444c', 2).box(1.5, 0.55, 3.2, 0, 3.05, -0.8, '#d8d2c4');
  const tram = lamps(new Shape(), 21, 2.3, 0.8); for (const z of [-7.2, 0, 7.2]) tram.box(2.4, 2.7, 6.8, 0, 0.35, z, '#ffffff', 0, '#d9d3c5').box(2.46, 1.1, 6, 0, 1.4, z, '#33444c', 2); tram.box(0.2, 1.4, 0.2, 0, 3, 0, '#5b6670');
  const fire = lamps(wheels(new Shape(), 8, 2.3), 8, 2.3, 0.9).box(2.4, 2.3, 7.8, 0, 0.5, 0, '#d13a28').box(0.7, 0.3, 6, 0.4, 2.8, -0.6, '#d8d2c4').box(1.6, 0.35, 0.5, 0, 2.8, 2.9, '#6fb2ff', 2);
  const ship = new Shape(); const hull = (y0: number, y1: number, c: string, k: number) => { const L = 11, W = 3.4 * k, a = [[0, L], [W, L * 0.45], [W, -L], [-W, -L], [-W, L * 0.45]]; a.forEach((p, i) => { const q = a[(i + 1) % 5]; ship.quad([q[0] * 0.85, y0, q[1] * 0.96], [p[0] * 0.85, y0, p[1] * 0.96], [p[0], y1, p[1]], [q[0], y1, q[1]], c); }); ship.tri([0, y1, L], [W, y1, L * 0.45], [-W, y1, L * 0.45], '#c9ab80').quad([-W, y1, L * 0.45], [W, y1, L * 0.45], [W, y1, -L], [-W, y1, -L], '#c9ab80'); }; hull(-0.6, 1.4, '#ffffff', 1); ship.box(5, 2.4, 10, 0, 1.4, -3, '#f4eee0', 3).box(4.2, 2, 4, 0, 3.8, -1, '#f4eee0', 3).cyl(0.7, 0.6, 2.2, 0, 3.8, -6, '#f0562f', 8);
  return [car, truck, bus, tram, fire, ship].map((s, i) => blender.get('auto' + i) ?? s.geo());
}
export function treeGeos() { const a = new Shape(), b = new Shape(), c = new Shape(); a.cyl(0.25, 0.18, 1.6, 0, -0.4, 0, '#6f5340', 5).cyl(1.9, 0, 3, 0, 1, 0, '#4a7a55', 7).cyl(1.5, 0, 2.7, 0, 2.7, 0, '#558761', 7).cyl(1, 0, 2.2, 0, 4.3, 0, '#619269', 7); b.cyl(0.3, 0.2, 2.2, 0, -0.4, 0, '#7a5a40', 5).cyl(1.2, 2, 1, 0, 1.6, 0, '#6b9a4f', 7).cyl(2, 1.6, 1.4, 0, 2.6, 0, '#79a857', 7).cyl(1.6, 0.4, 1.1, 0, 4, 0, '#87b562', 7); for (let i = 0; i < 6; i++) c.cyl(0.14, 0.02, 1.5 + (i % 3) * 0.5, Math.cos(i * 1.2) * 0.8, -0.2, Math.sin(i * 1.9) * 0.8, i % 2 ? '#a9a55c' : '#8c9a50', 4); return [a, b, c].map((s, i) => blender.get('baum' + i) ?? s.geo()); }
