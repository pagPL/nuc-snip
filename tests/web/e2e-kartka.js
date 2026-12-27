// Czysta kartka (Ctrl+N) i kasowanie zapisanych zrzutów (Kamila 27.12)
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
  const ok = (c, m) => { if (!c) { console.log('FAIL', m); process.exitCode = 1; } else console.log('ok', m); };
  const shot = 'data:image/png;base64,' + fs.readFileSync(__dirname + '/sample.png').toString('base64');
  const white = await p.evaluate(() => { const c = document.createElement('canvas'); c.width = 1200; c.height = 800; const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, 1200, 800); return c.toDataURL(); });
  const init = async (url, blank, browse) => { await p.evaluate(m => __dispatch(m), { t: 'init', brand: { title: 'NUC Snip' },
    palette: [{ hex: '#E5262B', name: 'czerwony', status: 'do poprawy', key: 'R' }, { hex: '#1F6FEB', name: 'niebieski', status: null, key: 'B' }],
    kinds: ['do poprawy', 'błąd'], kind: 0, projects: [], project: '', title: '', blank,
    settings: { snap: true, hops: true, colorStatus: true, compare: true, labels: true, agentSmall: true, lastColor: '#1F6FEB' },
    image: { url, unit: 1, agent: { w: 1200, h: 800 }, annotations: [] }, browse }); await p.waitForTimeout(250); };
  const last = t => p.evaluate(t => __sent.filter(m => m.t === t).pop(), t), count = t => p.evaluate(t => __sent.filter(m => m.t === t).length, t);
  const drag = async (a, c) => { const r = await p.locator('#cv').boundingBox(), s = await p.evaluate(() => [S.w, S.h]);
    const at = q => [r.x + q[0] * r.width / s[0], r.y + q[1] * r.height / s[1]];
    await p.mouse.move(...at(a)); await p.mouse.down(); await p.mouse.move(...at(c), { steps: 5 }); await p.mouse.up(); };

  // Ctrl+N w przeglądaniu: stan idzie do programu, także z pola uwagi
  await init(shot, false, { index: 4, count: 5 });
  await p.keyboard.press('Control+n');
  let m = await last('new'); ok(m && m.dirty === false && m.annotations.length === 0, 'Ctrl+N bez zmian: nic do zapisania');
  await drag([100, 50], [300, 150]); await p.keyboard.type('Popraw'); await p.keyboard.press('Control+n');
  m = await last('new'); ok(m.dirty && m.annotations[0].Note === 'Popraw', 'Ctrl+N z pola uwagi: uwagi idą do zapisu');
  await p.locator('#newPage').click(); ok((await count('new')) === 3, 'przycisk „Nowy” robi to samo');

  // kartka
  await init(white, true, null);
  ok((await p.evaluate(() => S.tool === K.Rect && !document.querySelector('#browse').classList.contains('show'))), 'kartka zaczyna od prostokąta');
  await p.keyboard.press('Control+n'); ok((await count('new')) === 3, 'Ctrl+N na pustej kartce nic nie robi');
  await drag([120, 120], [360, 220]); await p.evaluate(() => { S.items[0].Note = 'Czujnik'; });
  await p.keyboard.press('1'); await drag([700, 120], [940, 220]); await p.evaluate(() => { S.items[1].Note = 'Sterownik'; });
  await p.keyboard.press('7'); await drag([360, 170], [700, 170]);
  const it = await p.evaluate(() => S.items); ok(it.length === 3 && it[2].GlueA && it[2].GlueB, 'schemat: dwa bloki i przyczepiona strzałka');
  await p.keyboard.press('Control+n'); m = await last('new'); ok((await count('new')) === 4 && m.annotations.length === 3, 'Ctrl+N na zarysowanej kartce: następna');
  await p.screenshot({ path: __dirname + '/wynik-kartka.png' });
  await init(shot, false, null); ok(await p.evaluate(() => S.tool === K.Box), 'następny zrzut: znowu ramka');

  // kasowanie
  const open = async (images, notes) => { await p.locator('#cleanup').click(); await p.evaluate(m => __dispatch(m), { t: 'cleanup', images, notes, folder: 'C:\\Users\\<b>\\Zrzuty ekranu' }); };
  await open(12, 0);
  ok((await count('cleanup')) === 1 && /<b>/.test(await p.locator('#mFolder').textContent()), 'okienko pokazuje folder');
  ok(await p.evaluate(() => !document.querySelectorAll('#mActs button')[0].disabled && document.querySelectorAll('#mActs button')[1].disabled), 'brak plików MD: przycisk nieaktywny');
  await p.screenshot({ path: __dirname + '/wynik-kasuj.png' });
  await p.keyboard.press('Enter'); ok((await count('delete')) === 0 && !(await p.evaluate(() => modalOpen())) && (await count('finish')) === 0, 'Enter = Anuluj, nic nie kasuje');
  await open(12, 11); await p.getByText('Skasuj obrazy (12)').click(); ok((await last('delete')).images === true, 'skasuj obrazy');
  await open(0, 11); await p.getByText('Skasuj pliki MD (11)').click(); ok((await last('delete')).images === false && (await count('delete')) === 2, 'skasuj pliki MD');
  await p.evaluate(() => __dispatch({ t: 'browse', browse: { index: 0, count: 2 } })); ok((await p.locator('#browsePos').textContent()) === '1 / 2', 'licznik zdjęć po kasowaniu');
  // pasek mieści się także w wąskim oknie z przeglądaniem
  await init(shot, false, { index: 4, count: 125 });
  for (const w of [1600, 1500, 1280, 1000]) {
    await p.setViewportSize({ width: w, height: 760 }); await p.waitForTimeout(100);
    const over = await p.evaluate(() => { const v = [...document.querySelectorAll('#top > *')].map(e => e.getBoundingClientRect()).filter(r => r.width); return Math.max(...v.map(r => r.right)) - innerWidth + (v.some((r, i) => i && r.left < v[i - 1].right - 1) ? 1000 : 0) + (document.querySelector('#tools').scrollWidth > document.querySelector('#tools').clientWidth + 1 ? 2000 : 0); });
    ok(over <= 0, 'pasek mieści się w ' + w + ' px (' + Math.round(over) + ')');
  }
  ok(errs.length === 0, 'brak błędów JS ' + errs.join(' | '));
  await b.close();
})();
