import { expect, it } from 'vitest';
import { grow } from './town';
it('20 Spieljahre laufen stabil', () => { const s = grow(240); expect(s.pop).toBeGreaterThan(1500); expect(s.c.lost).toBe(false); expect(Number.isFinite(s.c.money)).toBe(true); }, 90000);
