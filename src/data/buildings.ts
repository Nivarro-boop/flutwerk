export type Zone = 'R' | 'C' | 'I' | 'O';
export type Cover = 'feuer' | 'polizei' | 'klinik' | 'schule' | 'park' | 'uni';
export type Group = 'energie' | 'wasser' | 'dienste' | 'parks' | 'gross';

export const ZONES: Record<Zone, { name: string; info: string; color: string; hiLevel: number; level: number }> = {
  R: { name: 'Wohnen', info: 'Hier ziehen Haushalte ein', color: '#6fbf73', hiLevel: 3, level: 0 },
  C: { name: 'Gewerbe', info: 'Läden brauchen Kunden und Waren', color: '#4f9bd9', hiLevel: 3, level: 0 },
  I: { name: 'Industrie', info: 'Stellt Waren her, laut und schmutzig', color: '#e0a83c', hiLevel: 4, level: 0 },
  O: { name: 'Büro', info: 'Sauber, braucht gebildete Leute', color: '#a583d6', hiLevel: 5, level: 3 },
};
/** Bewohner bzw. Arbeitsplätze je Stufe (1–5) auf einem 16-m-Grundstück. */
export const CAPACITY: Record<Zone, [number[], number[]]> = {
  R: [[6, 8, 10, 12, 14], [34, 52, 72, 98, 135]],
  C: [[5, 7, 9, 11, 13], [18, 28, 38, 50, 64]],
  I: [[9, 12, 15, 18, 22], [24, 34, 44, 56, 72]],
  O: [[10, 14, 18, 22, 26], [40, 62, 84, 112, 145]],
};
export const LEVEL_NAMES = ['Einfach', 'Solide', 'Gepflegt', 'Gehoben', 'Exquisit'];

export interface Service {
  name: string; info: string; group: Group; cost: number; upkeep: number; w: number; d: number; level: number; jobs: number;
  power?: number; water?: number; sewage?: number; garbage?: number;
  cover?: Cover; range?: number; shore?: boolean; pollution?: number; noise?: number; happy?: number; drain?: number; special?: 'faehre' | 'hafen' | 'sperrwerk' | 'wahrzeichen';
}
const s = (name: string, info: string, group: Group, cost: number, upkeep: number, w: number, d: number, level: number, jobs: number, x: Partial<Service> = {}): Service => ({ name, info, group, cost, upkeep, w, d, level, jobs, ...x });
export const SERVICES = {
  bio: s('Biomasseheizwerk', 'Stetige Energie, verarbeitet Reststoffe', 'energie', 16500, 265, 40, 32, 2, 14, { power: 880, garbage: 360, pollution: 14, noise: 12 }),
  waerme: s('Geothermiewerk', 'Grundlast ohne Abgase', 'energie', 68000, 470, 40, 32, 4, 18, { power: 3200, noise: 6 }),
  turm: s('Wasserturm', 'Lokale Trinkwasserversorgung', 'wasser', 4200, 62, 16, 16, 0, 2, { water: 780 }),
  filter: s('Pflanzenkläranlage', 'Grüne Becken reinigen das Abwasser', 'wasser', 8700, 123, 48, 32, 1, 7, { sewage: 1250, pollution: -4 }),
  kita: s('Kindertagesstätte', 'Frühe Bildung direkt im Wohngebiet', 'dienste', 3200, 78, 24, 24, 0, 8, { cover: 'schule', range: 390 }),
  bibliothek: s('Stadtbibliothek', 'Lesesaal und Lernplätze', 'dienste', 12200, 184, 32, 24, 2, 12, { cover: 'schule', range: 1080 }),
  rettung: s('Rettungsstation', 'Notversorgung im eigenen Quartier', 'dienste', 3600, 108, 24, 16, 1, 8, { cover: 'klinik', range: 510 }),
  revier: s('Polizeipräsidium', 'Große Einsatzreichweite', 'dienste', 23200, 380, 40, 32, 3, 42, { cover: 'polizei', range: 1650 }),
  loeschzug: s('Berufsfeuerwehr', 'Große Wache mit Übungsturm', 'dienste', 28500, 435, 40, 32, 3, 38, { cover: 'feuer', range: 1800, noise: 12 }),
  sport: s('Sportplatz', 'Rasenfeld mit Tribünen', 'parks', 7800, 96, 48, 32, 1, 5, { cover: 'park', range: 650, noise: 6 }),
  bad: s('Freibad', 'Schwimmbecken und Liegewiese', 'parks', 13800, 176, 40, 32, 2, 12, { cover: 'park', range: 900 }),
  pavillon: s('Kirschgarten', 'Stille Wege am Teepavillon', 'parks', 3700, 34, 24, 24, 0, 1, { cover: 'park', range: 460, pollution: -3 }),
  wind: s('Windrad', 'Sauberer Strom für den Anfang', 'energie', 3200, 45, 16, 16, 0, 0, { power: 320, noise: 8 }),
  solar: s('Solarfeld', 'Leiser Strom, braucht Platz', 'energie', 9500, 90, 48, 32, 2, 2, { power: 900 }),
  gezeiten: s('Gezeitenturbine', 'Nutzt Ebbe und Flut, nur am Ufer', 'energie', 24000, 210, 32, 24, 3, 6, { power: 2600, shore: true }),
  gas: s('Gaskraftwerk', 'Viel Strom, schmutzige Luft', 'energie', 38000, 780, 48, 40, 4, 30, { power: 6500, pollution: 55, noise: 25 }),
  brunnen: s('Brunnen', 'Trinkwasser für ein Viertel', 'wasser', 1800, 30, 16, 16, 0, 0, { water: 360 }),
  wasserwerk: s('Wasserwerk', 'Viel Wasser, nur am Ufer', 'wasser', 19000, 230, 32, 32, 2, 10, { water: 4200, shore: true }),
  sicker: s('Klärteich', 'Kleine Abwasserlösung, riecht etwas', 'wasser', 2200, 35, 32, 24, 0, 0, { sewage: 400, pollution: 12 }),
  klaerwerk: s('Klärwerk', 'Reinigt Abwasser im großen Stil', 'wasser', 22000, 260, 48, 32, 2, 12, { sewage: 4400, pollution: 8 }),
  pumpwerk: s('Pumpwerk', 'Legt überflutete Umgebung trocken', 'wasser', 7500, 120, 16, 16, 1, 2, { drain: 190 }),
  deponie: s('Deponie', 'Lagert Müll, stinkt', 'wasser', 5200, 90, 48, 32, 1, 6, { garbage: 900, pollution: 34, noise: 10 }),
  recycling: s('Wertstoffhof', 'Macht aus Müll wieder Ware', 'wasser', 18000, 240, 48, 32, 3, 24, { garbage: 3800, pollution: 6, noise: 12 }),
  wache: s('Feuerwache', 'Löscht Brände in der Umgebung', 'dienste', 6500, 160, 32, 24, 1, 12, { cover: 'feuer', range: 850, noise: 8 }),
  polizei: s('Polizeiposten', 'Hält die Gegend sicher', 'dienste', 6000, 150, 24, 24, 2, 12, { cover: 'polizei', range: 850 }),
  praxis: s('Ärztehaus', 'Grundversorgung im Viertel', 'dienste', 5500, 140, 24, 24, 1, 10, { cover: 'klinik', range: 750 }),
  klinik: s('Klinikum', 'Versorgt die halbe Stadt', 'dienste', 34000, 720, 48, 40, 4, 80, { cover: 'klinik', range: 1900 }),
  schule: s('Schule', 'Bildung ebnet den Weg ins Büro', 'dienste', 7000, 170, 40, 24, 1, 14, { cover: 'schule', range: 800 }),
  uni: s('Hochschule', 'Macht aus Schülern Fachkräfte', 'dienste', 42000, 820, 48, 48, 5, 90, { cover: 'uni', range: 2400, happy: 4 }),
  anleger: s('Fähranleger', 'Haltepunkt für Fährlinien', 'dienste', 4800, 60, 16, 24, 2, 3, { shore: true, special: 'faehre' }),
  hafen: s('Frachthafen', 'Verdoppelt den Erlös von Exporten', 'dienste', 46000, 640, 48, 48, 4, 70, { shore: true, special: 'hafen', pollution: 14, noise: 25 }),
  platz: s('Kleiner Platz', 'Bäume, Bänke, Brunnen', 'parks', 900, 12, 16, 16, 0, 0, { cover: 'park', range: 260 }),
  spiel: s('Spielwiese', 'Beliebt bei Familien', 'parks', 2200, 26, 32, 24, 1, 0, { cover: 'park', range: 420 }),
  park: s('Stadtpark', 'Großes Grün mit Teich', 'parks', 8200, 80, 48, 48, 2, 3, { cover: 'park', range: 780 }),
  markt: s('Marktplatz', 'Belebt die Läden ringsum', 'parks', 6400, 60, 32, 32, 3, 8, { cover: 'park', range: 560 }),
  sperrwerk: s('Sturmflutwehr', 'Senkt jede Sturmflut um drei Viertel', 'gross', 220000, 900, 48, 32, 5, 40, { shore: true, special: 'sperrwerk' }),
  leuchtturm: s('Himmelsleuchte', 'Wahrzeichen der Küste, +4 Zufriedenheit', 'gross', 150000, 400, 32, 32, 6, 12, { shore: true, special: 'wahrzeichen', happy: 4, cover: 'park', range: 900 }),
  oper: s('Muschelhaus', 'Konzerte für die ganze Stadt, +5 Zufriedenheit', 'gross', 260000, 900, 48, 48, 7, 120, { special: 'wahrzeichen', happy: 5, cover: 'park', range: 1100 }),
  gaerten: s('Hängende Gärten', 'Ein Wald in der Höhe, saugt Schmutz auf', 'gross', 320000, 800, 48, 48, 8, 60, { special: 'wahrzeichen', happy: 6, pollution: -90, cover: 'park', range: 1300 }),
  mondkraft: s('Mondkraftwerk', 'Speist die Stadt allein aus den Gezeiten', 'gross', 480000, 1200, 48, 48, 9, 90, { shore: true, special: 'wahrzeichen', power: 16000, happy: 5 }),
} satisfies Record<string, Service>;
export type ServiceKey = keyof typeof SERVICES;
export const SVC = SERVICES as Record<string, Service>;

export type District = 'hafen' | 'altstadt' | 'technik' | 'garten';
export const DISTRICTS: Record<District, { name: string; info: string; color: string }> = {
  hafen: { name: 'Hafenviertel', info: 'Industrie bringt 25 % mehr, dafür mehr Lärm', color: '#d9774a' },
  altstadt: { name: 'Altstadt', info: 'Bodenwert +15, nur niedrige Bauten', color: '#c9a45c' },
  technik: { name: 'Technikviertel', info: 'Büros bringen 25 % mehr', color: '#7f8fe0' },
  garten: { name: 'Gartenviertel', info: 'Zufriedenheit +8, Steuern −15 %', color: '#6db58a' },
};
export type Policy = 'pfahl' | 'freifahrt' | 'trennung' | 'nachtruhe';
export const POLICIES: Record<Policy, { name: string; info: string }> = {
  pfahl: { name: 'Bauen auf Pfählen', info: 'Neue Häuser stehen 1,6 m höher. Kostet 250 € je Neubau.' },
  freifahrt: { name: 'Freie Fahrt', info: 'Bus, Tram und Fähre gratis: mehr Fahrgäste, keine Einnahmen.' },
  trennung: { name: 'Mülltrennung', info: '30 % weniger Müll. 0,15 € je Einwohner und Tag.' },
  nachtruhe: { name: 'Nachtruhe', info: 'Lärm −30 %, Gewerbe bringt 8 % weniger.' },
};
