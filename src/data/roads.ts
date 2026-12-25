export type RoadType = 'weg' | 'strasse' | 'allee' | 'schnell' | 'deich';
export interface RoadDef { name: string; info: string; w: number; lanes: number; speed: number; cost: number; upkeep: number; noise: number; lots: boolean; dike?: number; level: number }
export const ROADS: Record<RoadType, RoadDef> = {
  weg: { name: 'Wohnweg', info: 'Schmal, leise, langsam', w: 8, lanes: 1, speed: 8, cost: 8, upkeep: 0.02, noise: 0.5, lots: true, level: 0 },
  strasse: { name: 'Straße', info: 'Das Rückgrat jedes Viertels', w: 12, lanes: 1, speed: 13, cost: 14, upkeep: 0.035, noise: 1, lots: true, level: 0 },
  allee: { name: 'Allee', info: 'Vier Spuren, für die Tram geeignet', w: 20, lanes: 2, speed: 16, cost: 32, upkeep: 0.07, noise: 1.4, lots: true, level: 2 },
  schnell: { name: 'Schnellstraße', info: 'Sehr schnell, ohne Grundstücke', w: 20, lanes: 2, speed: 27, cost: 48, upkeep: 0.1, noise: 2.2, lots: false, level: 3 },
  deich: { name: 'Deichstraße', info: 'Hält die Flut draußen', w: 10, lanes: 1, speed: 11, cost: 34, upkeep: 0.06, noise: 0.7, lots: false, dike: 3.6, level: 1 },
};
