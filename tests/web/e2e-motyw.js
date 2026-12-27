// Jasny / ciemny motyw: przełącznik w prawym górnym rogu, zapamiętanie, czytelność w obu motywach i w innych kolorach wariantu (Kamila 27.12)
const { chromium } = require('playwright'); const fs = require('fs'), path = require('path');
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1600, height: 900 }, deviceScaleFactor: 2 });
  const errs = []; p.on('pageerror', e => errs.push(e.message));
  await p.addInitScript(() => {
    const ls = []; window.__sent = [];
    window.chrome = { webview: { postMessage: m => window.__sent.push(JSON.parse(JSON.stringify(m))), addEventListener: (t, f) => ls.push(f) } };
    window.__dispatch = d => ls.forEach(f => f({ data: d }));
  });
  await p.goto('file://' + path.resolve(__dirname, '../../src/NucSnip/web/editor.html'));
  await p.addStyleTag({ content: '* { transition: none !important; }' });
  const ok = (c, m) => { if (!c) { console.log('FAIL', m); process.exitCode = 1; } else console.log('ok', m); };
  const url = 'data:image/png;base64,' + fs.readFileSync(path.join(__dirname, 'sample.png')).toString('base64');
  const NUC = { title: 'NUC Snip', barBg: '#2b2d31', barHover: '#40434a', canvasBg: '#323439', side: '#e6e7e9', border: '#d0d2d6', text: '#2b2d31', muted: '#5b5e65', accent: '#ffc93c', accentHover: '#ffd466', accentText: '#2b2d31' };
  const BLUE = { title: 'Inny', barBg: '#141619', barHover: '#33373d', canvasBg: '#1c1f23', side: '#e9ecef', border: '#d3d8de', text: '#0b0d10', muted: '#59606a', accent: '#0f4c81', accentHover: '#0b3c66', accentText: '#ffffff' };
  const COLORS = ['#E5262B', '#F28C1A', '#1A9E4B', '#1F6FEB', '#1B1B1B', '#FFFFFF'];
  const init = async (brand, light) => { await p.evaluate(m => __dispatch(m), { t: 'init', brand,
    palette: COLORS.slice(0, 5).map((hex, i) => ({ hex, name: 'k' + i, status: null, key: 'ROGBK'[i] })),
    kinds: ['do poprawy', 'błąd', 'pytanie', 'informacja'], kind: 0, projects: ['nuc'], project: 'nuc', title: 'Przycisk nie reaguje', blank: false,
    settings: { snap: true, hops: true, colorStatus: true, compare: true, labels: true, agentSmall: true, lastColor: '#E5262B', light },
    image: { url, unit: 1, agent: { w: 1568, h: 352 }, annotations: COLORS.map((Color, i) => ({ Kind: 0, A: { X: 60 + i * 240, Y: 60 }, B: { X: 240 + i * 240, Y: 200 }, Color, Note: 'Uwaga ' + (i + 1), Number: i + 1 })) }, browse: null }); await p.waitForTimeout(250); };
  const theme = () => p.evaluate(() => document.documentElement.dataset.theme), sent = () => p.evaluate(() => __sent.filter(m => m.t === 'setting' && m.key === 'light').map(m => m.value).join());
  const pixels = () => p.evaluate(() => cv.toDataURL());
  /** Napisy o za słabym kontraście z tłem (WCAG: 4,5; nieaktywne pomijamy). */
  const weak = () => p.evaluate(() => {
    const g = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
    const layers = el => { const l = []; for (let e = el; e; e = e.parentElement) l.unshift(getComputedStyle(e).backgroundColor); return l; };
    const paint = cs => { g.clearRect(0, 0, 1, 1); for (const c of cs) { g.fillStyle = c; g.fillRect(0, 0, 1, 1); } return [...g.getImageData(0, 0, 1, 1).data].slice(0, 3); };
    const lum = c => c.map(v => (v /= 255) <= .03928 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4).reduce((s, v, i) => s + v * [.2126, .7152, .0722][i], 0);
    const bad = [];
    for (const el of document.querySelectorAll('body *')) {
      const own = [...el.childNodes].some(n => n.nodeType === 3 && n.textContent.trim()) || ['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName) || el.matches('.tb svg, .rb svg, .btn svg');
      if (!own || !el.getClientRects().length || el.closest('#toast, #zoom, #loupe, .num, :disabled, script, option')) continue;
      const bg = layers(el), x = lum(paint(bg)), y = lum(paint([...bg, getComputedStyle(el).color])), r = (Math.max(x, y) + .05) / (Math.min(x, y) + .05);
      if (r < 4.5) bad.push((el.id || el.className.baseVal || el.className || el.tagName) + ' „' + el.textContent.trim().slice(0, 20) + '” ' + r.toFixed(1));
    }
    return bad;
  });

  await init(NUC, undefined);
  ok(await theme() === 'dark', 'bez zapisanego wyboru: ciemny');
  const r = await p.locator('#theme').boundingBox(); ok(r.x + r.width > 1600 - 20 && r.y < 20, 'ikona w prawym górnym rogu');
  const before = await pixels();
  await p.locator('#theme').click();
  ok(await theme() === 'light' && await sent() === 'true', 'klik: jasny, wybór idzie do programu');
  ok(await pixels() === before, 'zrzut i znaczniki bez zmian');
  await p.keyboard.press('Enter'); ok(await theme() === 'light' && (await p.evaluate(() => __sent.some(m => m.t === 'finish'))), 'Enter po kliknięciu wysyła, nie przełącza z powrotem');
  await p.locator('#theme').click(); ok(await theme() === 'dark' && await sent() === 'true,false', 'drugi klik: ciemny');

  for (const [name, brand] of [['nuc', NUC], ['inny', BLUE]]) for (const light of [false, true]) {
    await init(brand, light); const w = name + (light ? ' jasny' : ' ciemny');
    ok(await theme() === (light ? 'light' : 'dark'), w + ': zapamiętany motyw po otwarciu');
    const bad = await weak(); ok(!bad.length, w + ': napisy czytelne ' + bad.join(' | '));
    await p.screenshot({ path: path.join(__dirname, 'wynik-motyw-' + w.replace(' ', '-') + '.png') });
    if (name === 'nuc') { await p.evaluate(() => __dispatch({ t: 'cleanup', images: 3, notes: 0, folder: 'C:\\Zrzuty' })); await p.screenshot({ path: path.join(__dirname, 'wynik-motyw-okienko-' + (light ? 'jasny' : 'ciemny') + '.png') }); const m = await weak(); ok(!m.length, w + ': okienko czytelne ' + m.join(' | ')); await p.keyboard.press('Escape'); }
  }
  ok(!errs.length, 'bez błędów ' + errs.join()); await b.close();
})();
