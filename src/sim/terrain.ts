import { clamp, lerp, smooth, hash1 } from './geom';

export const WORLD = 2048, CELL = 8, N = WORLD / CELL + 1, HALF = WORLD / 2;
export type MapKind = 'delta' | 'inseln' | 'bucht';

function noise(seed: number, x: number, z: number) {
  const xi = Math.floor(x), zi = Math.floor(z), fx = x - xi, fz = z - zi, u = fx * fx * (3 - 2 * fx), v = fz * fz * (3 - 2 * fz);
  const h = (i: number, j: number) => hash1(Math.imul(i, 374761393) + Math.imul(j, 668265263) + seed);
  return lerp(lerp(h(xi, zi), h(xi + 1, zi), u), lerp(h(xi, zi + 1), h(xi + 1, zi + 1), u), v);
}
export function fbm(seed: number, x: number, z: number, o = 4) { let a = 0.5, s = 0, n = 0; for (let i = 0; i < o; i++) { s += a * noise(seed + i * 71, x, z); n += a; a *= 0.5; x *= 2.03; z *= 2.03; } return s / n; }

/** Deltalandschaft: Hügel im Norden, Marschland in der Mitte, Meer im Süden. */
export class Terrain {
  h = new Float32Array(N * N);
  entryX = 0;
  constructor(public seed: number, public kind: MapKind = 'delta') {
    const S = seed * 977, wob = (z: number, k: number) => (fbm(S + k * 13, z / 420, k * 3.1, 2) - 0.5);
    for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
      const x = i * CELL - HALF, z = j * CELL - HALF;
      const coast = (kind === 'bucht' ? 330 + 420 * smooth(150, 850, Math.abs(x)) : 560) + (fbm(S, x / 300, 7, 3) - 0.5) * 320;
      let h = 1.3 + fbm(S + 5, x / 260, z / 260, 4) * 6.5 - 1.2;
      const hill = smooth(0.42, 0.8, fbm(S + 9, x / 480, z / 480, 3) + smooth(-300, -1024, z) * 0.22 + smooth(520, 1000, Math.abs(x)) * 0.12);
      h += hill * 48;
      h = lerp(h, -9, smooth(-140, 90, z - coast + (kind === 'inseln' ? -120 : 0)));
      // Flussarme, die sich zum Meer hin auffächern
      const spread = smooth(-520, 520, z), main = 90 * Math.sin(S) + wob(z, 1) * 420;
      const arms = kind === 'inseln' ? [-1.35, -0.45, 0.5, 1.4] : kind === 'bucht' ? [0] : [-1, 0.12, 1.05];
      let d = 1e9;
      arms.forEach((a, k) => { d = Math.min(d, Math.abs(x - (main + a * 470 * spread + wob(z, 2 + k) * 190 * spread))); });
      if (kind === 'inseln') d = Math.min(d, Math.abs(z - (120 + wob(x, 9) * 260)) + 6);
      const w = kind === 'bucht' ? 30 : 22 + 12 * (1 - spread);
      h = lerp(Math.min(-4.5, h), h, smooth(w, w + 75, d));
      this.h[j * N + i] = h;
    }
    // Anschluss ans Festland: trockene, flache Stelle am Nordrand
    let best = 1e9;
    for (let x = -640; x <= 640; x += 32) {
      let bad = 0;
      for (let z = -1010; z < -560; z += 24) { const h = this.height(x, z); if (h < 1) bad += 60; bad += Math.abs(h - this.height(x, z + 24)) + h * 0.12; }
      // Der Anschluss braucht auch ein bebaubares Hinterland auf beiden Seiten.
      for (let z = -756; z <= -460; z += 16) for (let dx = -112; dx <= 304; dx += 16) {
        const h = this.height(x + dx, z);
        if (h < 1.4) bad += 12;
        bad += Math.abs(h - this.height(x + dx, z + 8)) * 0.19 + h * 0.006;
      }
      bad += Math.abs(x) * 0.02; if (bad < best) { best = bad; this.entryX = x; }
    }
  }
  /** Höhe exakt auf den gezeichneten Dreiecken. */
  height(x: number, z: number) {
    const fx = clamp((x + HALF) / CELL, 0, N - 1.001), fz = clamp((z + HALF) / CELL, 0, N - 1.001), i = Math.floor(fx), j = Math.floor(fz), u = fx - i, v = fz - j, k = j * N + i, h = this.h;
    return u + v < 1 ? h[k] + u * (h[k + 1] - h[k]) + v * (h[k + N] - h[k]) : h[k + N + 1] + (1 - u) * (h[k + N] - h[k + N + 1]) + (1 - v) * (h[k + 1] - h[k + N + 1]);
  }
  /** Gibt es offenes Wasser in Reichweite? */
  shore(x: number, z: number, r = 45) {
    for (let a = 0; a < 16; a++) for (const f of [0.6, 1]) if (this.height(x + Math.cos(a * 0.393) * r * f, z + Math.sin(a * 0.393) * r * f) < -1.5) return true;
    return false;
  }
}
