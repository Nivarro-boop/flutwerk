// Spielstände in IndexedDB, dazu Export und Import als Datei.
import type { SaveData } from './serialize';
export interface Slot { key: string; name: string; when: number; pop: number; day: number; auto: boolean; data: SaveData }
let db: Promise<IDBDatabase> | null = null;
const open = () => (db ??= new Promise((ok, no) => { const r = indexedDB.open('flutwerk', 1); r.onupgradeneeded = () => r.result.createObjectStore('slots', { keyPath: 'key' }); r.onsuccess = () => ok(r.result); r.onerror = () => no(r.error); }));
async function run<T>(mode: IDBTransactionMode, f: (s: IDBObjectStore) => IDBRequest<T>): Promise<T> { const d = await open(); return new Promise((ok, no) => { const t = d.transaction('slots', mode), r = f(t.objectStore('slots')); t.oncomplete = () => ok(r.result); t.onerror = t.onabort = () => no(t.error); }); }
export const putSlot = (s: Slot) => run('readwrite', o => o.put(s));
export const getSlots = async () => (await run<Slot[]>('readonly', o => o.getAll())).sort((a, b) => b.when - a.when);
export const delSlot = (k: string) => run('readwrite', o => o.delete(k));
export function download(s: Slot) { const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([JSON.stringify(s.data)], { type: 'application/json' })); a.download = s.name.replace(/[^\wäöüÄÖÜß -]/g, '') + '.flutwerk'; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 1000); }
export const pickFile = () => new Promise<SaveData>((ok, no) => { const i = document.createElement('input'); i.type = 'file'; i.accept = '.flutwerk,.json'; i.onchange = async () => { try { ok(JSON.parse(await i.files![0].text())); } catch { no(new Error('Die Datei ist kein Flutwerk-Spielstand')); } }; i.click(); });
