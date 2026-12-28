// Desktop-Hülle: liefert die gebauten Dateien über ein eigenes, sicheres Schema aus.
const { app, BrowserWindow, protocol, net, shell } = require('electron');
const path = require('node:path'), fs = require('node:fs'), { pathToFileURL } = require('node:url');
app.commandLine.appendSwitch('force_high_performance_gpu');
protocol.registerSchemesAsPrivileged([{ scheme: 'flutwerk', privileges: { standard: true, secure: true, supportFetchAPI: true, stream: true } }]);
const test = process.env.FLUTWERK_TEST, root = path.join(__dirname, '..', 'dist');
if (test) app.setPath('userData', path.join(app.getPath('temp'), 'flutwerk-test'));
app.whenReady().then(() => {
  protocol.handle('flutwerk', q => {
    const p = decodeURIComponent(new URL(q.url).pathname); if (test && p === '/test.json') return net.fetch(pathToFileURL(process.env.FLUTWERK_CITY).href);
    const f = path.normalize(path.join(root, p === '/' ? 'index.html' : p)); return f.startsWith(root + path.sep) ? net.fetch(pathToFileURL(f).href) : new Response('', { status: 403 });
  });
  const w = new BrowserWindow({ width: 1600, height: 900, minWidth: 900, minHeight: 600, backgroundColor: '#0f2a33', autoHideMenuBar: true, title: 'Flutwerk', webPreferences: { contextIsolation: true, nodeIntegration: false, sandbox: true, backgroundThrottling: !test } });
  w.removeMenu(); if (!test) w.maximize(); w.webContents.setWindowOpenHandler(({ url }) => { if (/^https:/.test(url)) shell.openExternal(url); return { action: 'deny' }; }); w.webContents.on('will-navigate', e => e.preventDefault());
  w.webContents.on('before-input-event', (e, i) => { if (i.type === 'keyDown' && i.key === 'F11') w.setFullScreen(!w.isFullScreen()); });
  w.loadURL('flutwerk://spiel/' + (test ? '?test' : ''));
  if (test) { // Automatischer Probelauf: Skript ausführen, Ergebnis und Bilder ablegen
    const log = []; w.webContents.on('console-message', e => { if (e.level === 'error' || e.level === 'warning') log.push(e.message.slice(0, 400)); });
    w.webContents.once('did-finish-load', async () => {
      try { const out = path.dirname(test), steps = JSON.parse(fs.readFileSync(test, 'utf8')), res = []; await new Promise(r => setTimeout(r, 2500)); for (const s of steps) { res.push([s.name, await w.webContents.executeJavaScript(s.js)]); if (s.shot) fs.writeFileSync(path.join(out, s.shot), (await w.webContents.capturePage()).toPNG()); } console.log(JSON.stringify({ res, log }, null, 1)); }
      catch (e) { console.log('FEHLER', e, log); } app.quit();
    });
  }
});
app.on('window-all-closed', () => app.quit());
