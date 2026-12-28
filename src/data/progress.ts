import type { MapKind } from '../sim/terrain';

export const STAGES = [
  { name: 'Lagerplatz', pop: 0, reward: 0 }, { name: 'Uferdorf', pop: 120, reward: 6000 }, { name: 'Marktflecken', pop: 450, reward: 12000 },
  { name: 'Kleinstadt', pop: 1100, reward: 20000 }, { name: 'Hafenstadt', pop: 2400, reward: 32000 }, { name: 'Kreisstadt', pop: 4500, reward: 50000 },
  { name: 'Großstadt', pop: 8000, reward: 80000 }, { name: 'Deltastadt', pop: 14000, reward: 120000 }, { name: 'Metropole', pop: 24000, reward: 180000 },
  { name: 'Gezeitenmetropole', pop: 40000, reward: 300000 },
];

/** Meilensteine nach Einwohnerzahl: feiner gestaffelt als die Stadtstufen, jede mit Prämie (Zahlung nur außerhalb der Sandbox). */
export const MILESTONES = [
  { pop: 250, name: 'Erste Siedler', reward: 3000 }, { pop: 750, name: 'Aufschwung', reward: 8000 },
  { pop: 1500, name: 'Wachstum', reward: 15000 }, { pop: 3000, name: 'Aufstrebende Stadt', reward: 30000 },
  { pop: 6000, name: 'Stolz der Region', reward: 55000 }, { pop: 10000, name: 'Metropolenluft', reward: 100000 },
  { pop: 18000, name: 'Glanzlichter', reward: 160000 }, { pop: 30000, name: 'Tidenmetropole', reward: 260000 },
  { pop: 50000, name: 'Legende des Deltas', reward: 500000 },
];
/** Kennzahlen, auf die sich Aufträge und Szenarien beziehen. */
export type Metric = 'pop' | 'happy' | 'money' | 'jobs' | 'stage' | 'income' | 'edu' | 'transit' | 'export' | 'parks' | 'dikes' | 'surges' | 'landmarks' | 'clean' | 'days';
export interface Goal { m: Metric; v: number; text: string }
export const TASKS: { title: string; goal: Goal; reward: number }[] = [
  { title: 'Die ersten Lichter', goal: { m: 'pop', v: 40, text: '40 Einwohner' }, reward: 3000 },
  { title: 'Arbeit für alle', goal: { m: 'jobs', v: 60, text: '60 besetzte Arbeitsplätze' }, reward: 4000 },
  { title: 'Grüne Flecken', goal: { m: 'parks', v: 3, text: '3 Parks oder Plätze' }, reward: 3500 },
  { title: 'Schwarze Zahlen', goal: { m: 'income', v: 500, text: '500 € Überschuss am Tag' }, reward: 6000 },
  { title: 'Trockene Füße', goal: { m: 'dikes', v: 400, text: '400 m Deichstraße' }, reward: 9000 },
  { title: 'Umsteigen, bitte', goal: { m: 'transit', v: 150, text: '150 Fahrgäste am Tag' }, reward: 12000 },
  { title: 'Kluge Köpfe', goal: { m: 'edu', v: 45, text: '45 % Bildung' }, reward: 16000 },
  { title: 'Volle Container', goal: { m: 'export', v: 250, text: '250 Waren Export am Tag' }, reward: 18000 },
  { title: 'Sturmerprobt', goal: { m: 'surges', v: 2, text: '2 Sturmfluten überstanden' }, reward: 20000 },
  { title: 'Gute Stimmung', goal: { m: 'happy', v: 75, text: '75 % Zufriedenheit' }, reward: 25000 },
  { title: 'Weithin sichtbar', goal: { m: 'landmarks', v: 1, text: '1 Großprojekt' }, reward: 50000 },
  { title: 'Fünf auf einen Streich', goal: { m: 'landmarks', v: 5, text: 'Alle 5 Großprojekte' }, reward: 300000 },
];
export interface Scenario { key: string; name: string; info: string; seed: number; kind: MapKind; money: number; goals: Goal[]; days: number; surge?: number }
export const SCENARIOS: Scenario[] = [
  { key: 'anfang', name: 'Land in Sicht', info: 'Gründe deine erste Siedlung im Delta. Gut zum Lernen.', seed: 11, kind: 'delta', money: 70000, days: 40, goals: [{ m: 'pop', v: 600, text: '600 Einwohner' }, { m: 'happy', v: 60, text: '60 % Zufriedenheit' }] },
  { key: 'deich', name: 'Hinter dem Deich', info: 'Sturmfluten kommen früh und oft. Schütze die Stadt.', seed: 23, kind: 'bucht', money: 90000, days: 60, surge: 5, goals: [{ m: 'surges', v: 5, text: '5 Sturmfluten überstanden' }, { m: 'pop', v: 1500, text: '1.500 Einwohner' }] },
  { key: 'inseln', name: 'Vier Ufer', info: 'Lauter Inseln. Ohne Brücken und Fähren geht nichts.', seed: 37, kind: 'inseln', money: 120000, days: 70, goals: [{ m: 'transit', v: 800, text: '800 Fahrgäste am Tag' }, { m: 'pop', v: 3000, text: '3.000 Einwohner' }] },
  { key: 'export', name: 'Das große Geschäft', info: 'Bau eine Industriestadt, die trotzdem lebenswert ist.', seed: 52, kind: 'delta', money: 100000, days: 80, goals: [{ m: 'export', v: 1500, text: '1.500 Waren Export am Tag' }, { m: 'clean', v: 80, text: '80 % saubere Wohnlagen' }] },
  { key: 'mond', name: 'Stadt des Mondes', info: 'Die Krönung: eine Metropole im Takt der Gezeiten.', seed: 68, kind: 'delta', money: 150000, days: 200, goals: [{ m: 'pop', v: 25000, text: '25.000 Einwohner' }, { m: 'landmarks', v: 3, text: '3 Großprojekte' }] },
];
