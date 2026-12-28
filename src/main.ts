import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { FinishPass } from './render/finish';
import { Env, U } from './world/env';
import { CityView } from './render/cityview';
import { Tools } from './tools/tools';
import { UI, type Settings } from './ui/ui';
import { Sound } from './ui/audio';
import { delSlot, download, getSlots, pickFile, putSlot, type Slot } from './save/store';
import { clamp } from './sim/geom';
import type { Stats } from './sim/sim';
import type { ToWorker } from './sim/worker';
import type { Options } from './sim/city';

const canvas = document.getElementById('welt') as HTMLCanvasElement;
const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 0.96; renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFShadowMap;
const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(42, 1, 2, 9000), env = new Env(scene), view = new CityView(scene), sound = new Sound();
// Leuchten (Bloom) für Fenster, Laternen und Sonnenglanz; bei niedriger Qualität wird direkt gezeichnet.
const composer = new EffectComposer(renderer, new THREE.WebGLRenderTarget(1, 1, { type: THREE.HalfFloatType, samples: 4, depthTexture: new THREE.DepthTexture(1, 1, THREE.UnsignedIntType) })), bloom = new UnrealBloomPass(new THREE.Vector2(1, 1), 0.3, 0.55, 1); composer.addPass(new RenderPass(scene, cam)); composer.addPass(new FinishPass(cam, U.night)); composer.addPass(bloom); composer.addPass(new OutputPass()); renderer.info.autoReset = false;
const settings: Settings = { quality: 2, sound: 0.7, music: 0.5, tutorial: true, ...JSON.parse(localStorage.getItem('flutwerk') ?? '{}') };

// ── Verbindung zur Simulation ─────────────────────────────────────
const worker = new Worker(new URL('./sim/worker.ts', import.meta.url), { type: 'module' }), send = (m: ToWorker) => worker.postMessage(m);
let stats: Stats | null = null, tick = 400, tickAt = 0, inspecting = 0, seq = 1, running = false, simMs = 0, opt: Options | null = null; const saves = new Map<number, { key: string; name: string; auto: boolean }>();
const rig = { x: 0, z: -600, yaw: 0.6, pitch: 0.75, d: 420, tx: 0, tz: -600, td: 420, tyaw: 0.6, tpitch: 0.75 };

const ui = new UI({
  settings, cmd: c => send({ m: 'cmd', c, id: seq++ }), tool: t => tools?.set(t), speed: v => send({ m: 'speed', v }), view: v => { send({ m: 'view', v }); if (v === 'aus' || v === 'flut') view.setView({ v }); }, focus: (x, z) => { rig.tx = x; rig.tz = z; rig.td = Math.min(rig.td, 260); },
  inspect: id => { inspecting = id; view.selected = id; if (id) send({ m: 'inspect', id }); }, problems: () => send({ m: 'problems' }), newGame: o => { sound.start(); send({ m: 'new', opt: o }); }, load: s => { sound.start(); send({ m: 'load', data: s.data }); }, save: n => save(n, false), slots: getSlots, remove: delSlot, exportSlot: download,
  importFile: () => void pickFile().then(d => { sound.start(); send({ m: 'load', data: d }); }).catch(e => ui.toast(e.message, 'warn')), apply: () => apply(), click: () => { sound.start(); sound.play('klick'); }, paused: on => { running = !on; }, quit: /Electron/.test(navigator.userAgent) ? () => window.close() : undefined,
});
const tools = new Tools(view, { cmd: c => send({ m: 'cmd', c, id: seq++ }), tip: (t, b) => ui.tip(t, b), pick: () => pickHouse(), inspect: id => { inspecting = id; view.selected = id; if (id) send({ m: 'inspect', id }); else if (ui.panel === 'haus') ui.open(null); }, sandbox: () => !!stats?.sandbox, money: () => stats?.money ?? 0 });
ui.host2 = () => ({ edges: view.mirror?.edges.size ?? 0, zoned: view.mirror ? [...view.mirror.lots.values()].filter(l => l.zone).length : 0 });
function save(name: string, auto: boolean) { const id = seq++; saves.set(id, { key: auto ? 'auto' : 'stadt-' + name, name, auto }); send({ m: 'save', id }); }

let lineKey = '';
worker.onmessage = ev => {
  const q = ev.data;
  switch (q.m) {
    case 'world': { opt = q.opt; view.reset(q.opt); env.build(view.mirror.terrain); const x = view.mirror.terrain.entryX; Object.assign(rig, { x, z: -640, tx: x, tz: -640, d: 900, td: 430, yaw: 0.2, tyaw: 0.55, pitch: 0.95, tpitch: 0.72 }); stats = null; lineKey = ''; view.drawLines([]); ui.started(q.opt); tools.set({ k: 'zeiger' }); break; }
    case 'sync': view.sync(q); tools.refresh(); if (ui.tool.k === 'viertel') view.showDistricts(true); break;
    case 'wet': env.setWet(q.wet); break;
    case 'cars': view.setCars(q.p); tick = q.tick; tickAt = performance.now(); break;
    case 'stats': { stats = q.s; simMs = q.ms; ui.update(q.s, q); for (const n of q.news) if (n.kind !== 'info') sound.play(n.kind); const k = JSON.stringify([ui.tab === 'linie' || ui.panel === 'linien', q.lines.map((l: any) => [l.id, l.stops.length])]); if (k !== lineKey) { lineKey = k; view.drawLines(ui.tab === 'linie' || ui.panel === 'linien' ? q.lines : []); } if (inspecting) send({ m: 'inspect', id: inspecting }); break; }
    case 'res': if (q.r.ok) { sound.play(q.t === 'raze' ? 'weg' : q.t === 'zone' || q.t === 'district' ? 'zone' : 'bau'); if (q.r.msg) ui.toast(q.r.msg); } else if (q.r.msg) { ui.toast(q.r.msg, 'warn'); sound.play('nein'); } break;
    case 'inspect': if (inspecting || !q.b) { if (!q.b) inspecting = view.selected = 0; if (!q.b || q.b.id === inspecting) ui.setHouse(q.b, q.people ?? []); } break;
    case 'problems': ui.setProblems(q.p); break;
    case 'view': if (ui.view === q.v) view.setView(q); break;
    case 'saved': { const s = saves.get(q.id); saves.delete(q.id); if (s) putSlot({ ...s, when: Date.now(), pop: q.pop, day: q.day, data: q.data }).then(() => ui.toast(s.auto ? 'Automatisch gesichert' : 'Gespeichert', s.auto ? 'info' : 'gut')).catch(() => ui.toast('Speichern fehlgeschlagen: kein Speicherplatz', 'warn')); break; }
    case 'error': ui.toast(q.on === 'load' ? 'Laden fehlgeschlagen: ' + q.text : 'Fehler in der Simulation: ' + q.text, 'warn'); console.error('sim', q.on, q.text); break;
  }
};
worker.onerror = e => { console.error('worker', e.message); ui.toast('Die Simulation konnte nicht starten', 'warn'); };
setInterval(() => running && send({ m: 'problems' }), 2500); setInterval(() => { if (running && opt && ui.speed) save(opt.name, true); }, 180000);

function apply() { localStorage.setItem('flutwerk', JSON.stringify(settings)); renderer.setPixelRatio([0.8, Math.min(devicePixelRatio, 1.25), Math.min(devicePixelRatio, 2)][settings.quality]); env.shadows([0, 2048, 4096][settings.quality]); env.mirrorOn = settings.quality === 2; view.setBlender(settings.quality > 0); sound.vol = { all: settings.sound, music: settings.music }; sound.apply(); resize(); }
function resize() { renderer.setSize(innerWidth, innerHeight, false); composer.setPixelRatio(renderer.getPixelRatio()); composer.setSize(innerWidth, innerHeight); cam.aspect = innerWidth / Math.max(1, innerHeight); cam.updateProjectionMatrix(); }
window.addEventListener('resize', resize);

// ── Eingabe ───────────────────────────────────────────────────────
const ray = new THREE.Raycaster(), mouse = new THREE.Vector2(9, 9), keys = new Set<string>(); let drag: { b: number; x: number; y: number; moved: number } | null = null;
/** Schneidet den Mausstrahl mit Gelände bzw. Wasserfläche. */
function ground() { if (!view.mirror || Math.abs(mouse.x) > 1) return null; ray.setFromCamera(mouse, cam); const o = ray.ray.origin, d = ray.ray.direction, T = view.mirror.terrain, f = (t: number) => o.y + d.y * t - Math.max(T.height(o.x + d.x * t, o.z + d.z * t), -0.2); if (d.y > -0.01) return null; let t = 0, s = 6; for (let i = 0; i < 900; i++) { if (f(t + s) < 0) { for (let k = 0; k < 14; k++) { s /= 2; if (f(t + s) > 0) t += s; } return { x: clamp(o.x + d.x * t, -1010, 1010), z: clamp(o.z + d.z * t, -1010, 1010) }; } t += s; s = Math.max(4, f(t) * 0.5); } return null; }
function pickHouse() { if (Math.abs(mouse.x) > 1) return 0; ray.setFromCamera(mouse, cam); return view.pick(ray); }
const at = (e: PointerEvent) => mouse.set((e.clientX / innerWidth) * 2 - 1, 1 - (e.clientY / innerHeight) * 2);
canvas.addEventListener('contextmenu', e => e.preventDefault());
canvas.addEventListener('pointerdown', e => { (document.activeElement as HTMLElement)?.blur?.(); if (ui.menuOpen) return; at(e); sound.start(); if (e.button === 0) { tools.move(ground()); tools.press(); } else drag = { b: e.button, x: e.clientX, y: e.clientY, moved: 0 }; canvas.setPointerCapture(e.pointerId); });
canvas.addEventListener('pointermove', e => { at(e); if (drag) { const dx = e.clientX - drag.x, dy = e.clientY - drag.y; drag.x = e.clientX; drag.y = e.clientY; drag.moved += Math.abs(dx) + Math.abs(dy); if (drag.b === 2) { rig.tyaw -= dx * 0.005; rig.tpitch = clamp(rig.tpitch + dy * 0.004, 0.16, 1.5); } else { const k = rig.d * 0.0014, s = Math.sin(rig.yaw), c = Math.cos(rig.yaw); rig.tx -= (dx * c + dy * s) * k; rig.tz -= (-dx * s + dy * c) * k; } } else tools.move(ground()); });
canvas.addEventListener('pointerup', e => { if (e.button === 0) tools.release(); else if (drag) { if (drag.b === 2 && drag.moved < 6) back(); drag = null; } });
canvas.addEventListener('wheel', e => { e.preventDefault(); if (ui.menuOpen) return; const g = ground(), k = Math.exp(clamp(e.deltaY, -120, 120) * 0.0016), n = clamp(rig.td * k, 28, 1700); if (g && n < rig.td) { const f = 1 - n / rig.td; rig.tx += (g.x - rig.tx) * f; rig.tz += (g.z - rig.tz) * f; } rig.td = n; }, { passive: false });
function back() { if (tools.cancel()) return; if (ui.tab) ui.closeTab(); else if (ui.panel) ui.open(null); else return false; return true; }
window.addEventListener('keydown', e => {
  if ((e.target as HTMLElement).matches?.('input:not([type=range]):not([type=checkbox]),select')) return; const k = e.key.toLowerCase(); if (k === 'f5') { e.preventDefault(); if (ui.inGame && opt) save(opt.name, false); return; }
  if (k === 'escape') { if (ui.menuOpen) ui.resume(); else if (!tools.cancel() && !(ui.tab ? (ui.closeTab(), true) : ui.panel ? (ui.open(null), true) : false)) ui.menu(); return; } if (ui.menuOpen) return;
  if (e.ctrlKey && k === 'z') { e.preventDefault(); send({ m: 'cmd', c: { t: 'undo' }, id: seq++ }); return; } if (e.ctrlKey || e.altKey) return; if (k === ' ') { e.preventDefault(); ui.setSpeed(ui.speed ? 0 : 1); } if (k === '1') ui.setSpeed(1); if (k === '2') ui.setSpeed(2); if (k === '3') ui.setSpeed(4); if (k === 'c') ui.toggleCurve(); if (k === 'v') ui.toggleHi(); if (k === 'enter' && ui.tool.k === 'linie') { e.preventDefault(); tools.finish(); } keys.add(k);
});
window.addEventListener('keyup', e => keys.delete(e.key.toLowerCase())); window.addEventListener('blur', () => keys.clear());

// ── Bildschleife ──────────────────────────────────────────────────
let last = performance.now(), fps = 60, demo = 0; const focus = new THREE.Vector3();
function frame(now: number) {
  requestAnimationFrame(frame); const real = (now - last) / 1000, dt = Math.min(0.1, Math.max(0.0001, real)); last = now; fps += (1 / Math.max(real, 0.001) - fps) * 0.05; if (!view.mirror) return;
  if (!ui.menuOpen) { const v = rig.d * dt * 1.1, s = Math.sin(rig.yaw), c = Math.cos(rig.yaw), r = +(keys.has('d') || keys.has('arrowright')) - +(keys.has('a') || keys.has('arrowleft')), f = +(keys.has('w') || keys.has('arrowup')) - +(keys.has('s') || keys.has('arrowdown')); rig.tx += (r * c - f * s) * v; rig.tz += (-r * s - f * c) * v; rig.tyaw += (+keys.has('q') - +keys.has('e')) * dt * 1.6; }
  if (!ui.inGame) { demo += dt; rig.tyaw = 0.5 + demo * 0.02; } const k = 1 - Math.exp(-dt * 9); rig.tx = clamp(rig.tx, -1000, 1000); rig.tz = clamp(rig.tz, -1000, 1000); rig.x += (rig.tx - rig.x) * k; rig.z += (rig.tz - rig.z) * k; rig.d += (rig.td - rig.d) * k; rig.yaw += (rig.tyaw - rig.yaw) * k; rig.pitch += (rig.tpitch - rig.pitch) * k;
  const T = view.mirror.terrain, gy = Math.max(T.height(rig.x, rig.z), 0), cp = Math.cos(rig.pitch); focus.set(rig.x, gy, rig.z); cam.position.set(rig.x + Math.sin(rig.yaw) * cp * rig.d, gy + Math.sin(rig.pitch) * rig.d, rig.z + Math.cos(rig.yaw) * cp * rig.d); cam.position.y = Math.max(cam.position.y, T.height(cam.position.x, cam.position.z) + 6, 5); cam.near = clamp(rig.d * 0.02, 1, 20); cam.updateProjectionMatrix(); cam.lookAt(focus);
  const hour = ((tick + (ui.speed && running ? ((now - tickAt) / 1000) * 10 * ui.speed : 0)) / 50) % 24; env.update(dt, hour, stats?.level ?? 0, stats?.weather ?? 'klar', focus, rig.d, cam.position); view.update(dt, [], !running); view.life.update(dt, { hour, weather: stats?.weather ?? 'klar', speed: !ui.inGame ? 1 : running ? ui.speed : 0, x: rig.x, z: rig.z, dist: rig.d, ferries: view.ferries() }); tools.draw(); sound.update(clamp(1 - rig.d / 900, 0, 1), U.wetness.value, U.night.value); renderer.info.reset(); env.reflect(renderer, scene, now, settings.quality ? 700 : 4000); env.mirror(renderer, scene, cam, [view.ghost, view.lineGroup, view.life.wake]); if (settings.quality) { const n = U.night.value; bloom.strength = 0.16 + n * 0.28; bloom.threshold = 1.7 - n * 1.0; composer.render(); } else renderer.render(scene, cam);
}
apply(); send({ m: 'new', opt: { name: 'Titel', seed: 42, kind: 'delta', money: 1, sandbox: true } });
// Titelbild: Landschaft hinter dem Menü zeigen, ohne ein Spiel zu starten
const started = ui.started.bind(ui); let title = true; ui.started = o => { if (title) { title = false; ui.inGame = false; send({ m: 'speed', v: 1 }); ui.menu(); Object.assign(rig, { x: 0, z: 40, tx: 0, tz: 40, d: 620, td: 620, pitch: 0.42, tpitch: 0.42 }); } else started(o); };
requestAnimationFrame(frame);
if (import.meta.env.DEV || location.search === '?test') (window as any).fw = { rig, view, ui, send, tools, renderer, stats: () => stats, info: () => ({ fps: Math.round(fps), simMs, calls: renderer.info.render.calls, tris: renderer.info.render.triangles }) };
export type { Slot };
