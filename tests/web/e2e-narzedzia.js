// Zakreślacz, próbnik koloru, zamazywanie danych, „tylko tekst”. Program (C#) jest tu udawany: odpowiedzi podaje test.
const { chromium } = require('playwright'); const fs = require('fs'), path = require('path');
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1600, height: 900 } });
  const errs = []; p.on('pageerror', e => errs.push(e.message)); p.on('console', m => { if (m.type() === 'error') errs.push(m.text()); });
  await p.addInitScript(() => {
    const ls = []; window.__sent = [];
    window.chrome = { webview: { postMessage: m => window.__sent.push(JSON.parse(JSON.stringify(m))), addEventListener: (t, f) => ls.push(f) } };
    window.__dispatch = d => ls.forEach(f => f({ data: d }));
  });
  await p.goto('file://' + path.resolve(__dirname, '../../src/NucSnip/web/editor.html').replace(/\\/g, '/'));
  const img = 'data:image/png;base64,' + fs.readFileSync(path.join(__dirname, 'sample.png')).toString('base64');
  const ok = (c, m) => { if (!c) { console.log('FAIL', m); process.exitCode = 1; } else console.log('ok', m); };
  const init = (more) => p.evaluate(([img, more]) => __dispatch({ t: 'init', brand: { title: 'NUC Snip' },
    palette: [{hex:'#E5262B',name:'czerwony',status:'do poprawy',key:'R'},{hex:'#1A9E4B',name:'zielony',status:'OK',key:'G'}],
    kinds: ['do poprawy','błąd','pytanie','informacja'], kind: 0, projects: [], project: '', title: '',
    settings: { colorStatus: true, compare: true, labels: true, agentSmall: true, snap: true, hops: true, lastColor: '#E5262B' },
    image: { url: img, unit: 1, agent: { w: 1568, h: 352 }, annotations: [] }, browse: null, ...more }), [img, more || {}]);
  let box; const at = (x, y) => [box.x + x * box.width / 1568, box.y + y * box.height / 352];
  const fresh = async more => { await p.evaluate(() => __dispatch({ t: 'clear' })); await init(more); await p.waitForTimeout(200); box = await p.locator('#cv').boundingBox(); await p.locator('#stage').focus(); };
  const drag = async (...pts) => { await p.mouse.move(...at(...pts[0])); await p.mouse.down(); for (const q of pts.slice(1)) await p.mouse.move(...at(...q), { steps: 6 }); await p.mouse.up(); };
  const get = () => p.evaluate(() => S.items), last = t => p.evaluate(t => __sent.filter(m => m.t === t).pop(), t), count = t => p.evaluate(t => __sent.filter(m => m.t === t).length, t);
  const host = m => p.evaluate(m => __dispatch(m), m), toast = () => p.locator('#toast').textContent();
  const px = (x, y) => p.evaluate(([x, y]) => [...ctx.getImageData(x, y, 1, 1).data].slice(0, 3), [x, y]);

  // ---------- zakreślacz ----------
  await fresh(); const before = await px(300, 100);
  await p.keyboard.press('h'); await drag([200, 100], [300, 100], [400, 110]);
  let it = await get();
  ok(it.length === 1 && it[0].Kind === 17 && it[0].Points.length > 5 && it[0].Number === 0 && it[0].Color === '#F2B705', 'zakreślacz: odręczna linia, żółta, bez numeru');
  ok(it[0].A.X === 200 && Math.abs(it[0].B.X - 400) < 4, 'obszar z punktów'); await p.keyboard.press('v'); await p.mouse.click(...at(1500, 340));
  const yellow = await px(300, 100), mix = before.map((v, i) => v + ([0xF2, 0xB7, 0x05][i] - v) * 97 / 255);
  ok(yellow.every((v, i) => Math.abs(v - mix[i]) < 4), 'półprzezroczysty: ' + before + ' ➜ ' + yellow);
  ok((await p.evaluate(() => S.color)) === '#E5262B', 'kolor uwag bez zmian');
  await p.mouse.click(...at(300, 104)); ok((await p.evaluate(() => S.sel)) === 0, 'klik w zakreślenie zaznacza');
  await drag([300, 104], [350, 154]); it = await get(); ok(Math.abs(it[0].Points[0].X - 250) < 4 && Math.abs(it[0].Points[0].Y - 150) < 4, 'daje się przesunąć');
  await p.keyboard.press('Control+c'); await p.keyboard.press('Control+v'); ok((await get()).length === 2, 'kopiowanie');
  await p.keyboard.press('h'); await p.mouse.click(...at(1500, 340)); await p.locator('#rail [data-hex="#1A9E4B"]').click();
  ok(await p.evaluate(() => S.marker === '#1A9E4B' && S.color === '#E5262B') && !(await p.evaluate(() => __sent.some(m => m.key === 'lastColor'))), 'zakreślacz ma własny kolor');
  await p.keyboard.down('Shift'); await drag([700, 100], [800, 108], [900, 110]); await p.keyboard.up('Shift'); it = await get();
  ok(it[2].Points.length === 2 && it[2].Points[0].Y === it[2].Points[1].Y, 'Shift = prosta linia');
  await p.mouse.click(...at(1000, 200)); ok((await get()).length === 3, 'samo kliknięcie nic nie zostawia');
  await p.keyboard.press('v'); await p.mouse.dblclick(...at(800, 100)); await p.keyboard.type('ważne'); await p.keyboard.press('Escape');
  ok((await get())[2].Note === 'ważne' && (await p.locator('.note').count()) === 1, 'dwuklik – uwaga do zakreślenia');
  await p.keyboard.press('Control+a'); await p.keyboard.press('Delete'); ok((await get()).length === 0, 'usuwanie');

  // ---------- próbnik koloru ----------
  const want = await p.evaluate(() => { const c = document.createElement('canvas'); c.width = S.w; c.height = S.h; const g = c.getContext('2d'); g.drawImage(S.img, 0, 0); return [[60, 30], [700, 200]].map(([x, y]) => '#' + [...g.getImageData(x, y, 1, 1).data].slice(0, 3).map(v => v.toString(16).padStart(2, '0')).join('').toUpperCase()); });
  await p.keyboard.press('k'); await p.mouse.move(...at(60, 30));
  ok(await p.locator('#loupe').isVisible() && (await p.locator('#loupe span').textContent()) === want[0], 'lupa pokazuje kod ' + want[0]);
  await p.mouse.click(...at(60, 30)); await p.mouse.click(...at(700, 200)); it = await get();
  ok(it.length === 2 && it[0].Kind === 2 && it[0].Note === 'kolor ' + want[0] && it[1].Note === 'kolor ' + want[1] && it[1].Number === 2, 'dwa kliknięcia = dwa numery z kodem');
  await p.keyboard.press('Escape'); ok(!(await p.evaluate(() => S.pick || modalOpen())) && !(await p.locator('#loupe').isVisible()), 'Esc kończy próbnik, nie zamyka edytora');
  await p.keyboard.press('r'); await drag([200, 100], [400, 200]); await p.keyboard.type('Zły odcień'); await p.keyboard.press('Escape');
  await p.keyboard.press('k'); await p.mouse.click(...at(60, 30)); await p.mouse.click(...at(700, 200)); it = await get();
  ok(it.length === 3 && it[2].Note === 'Zły odcień ' + want[0] + ', ' + want[1], 'zaznaczona ramka: kod dopisany do jej uwagi');
  await p.keyboard.down('Shift'); await p.mouse.click(...at(60, 30)); await p.keyboard.up('Shift'); ok((await get()).length === 4, 'Shift + klik = osobny numer');
  await p.keyboard.press('Control+z'); await p.keyboard.press('Control+z'); ok((await get())[2].Note === 'Zły odcień ' + want[0], 'Ctrl+Z cofa');
  await p.keyboard.press('v'); await p.mouse.move(...at(500, 300)); ok(!(await p.locator('#loupe').isVisible()), 'inne narzędzie chowa lupę');

  // ---------- zamazywanie e-maili i telefonów ----------
  await fresh(); await p.locator('#rail [data-redact]').click(); let m = await last('redact');
  ok(m && m.id > 0 && Array.isArray(m.annotations), 'prośba do programu ze stanem edytora');
  let sent = await count('finish'); await p.keyboard.press('Enter'); await p.keyboard.press('p'); await p.keyboard.press('ArrowRight');
  ok((await count('finish')) === sent && (await count('trim')) === 0 && (await count('step')) === 0, 'Enter w trakcie szukania czeka');
  await host({ t: 'redact', id: m.id + 99, error: null, mails: 9, phones: 0, rects: [[0, 0, 9, 9]] }); ok((await get()).length === 0, 'obca odpowiedź pominięta');
  await host({ t: 'redact', id: m.id, error: null, mails: 2, phones: 1, rects: [[100, 50, 120, 24], [100, 90, 120, 24], [300, 50, 90, 24]] });
  const fin = await last('finish');
  ok((await count('finish')) === sent + 1 && fin.annotations.length === 3 && fin.annotations.every(a => a.Kind === 5), 'po zamazaniu Enter wysyła z rozmyciami');
  ok((await toast()).startsWith('Zamazane: 2 e-maile i 1 telefon'), 'komunikat: ' + await toast());
  await p.keyboard.press('Shift+M'); m = await last('redact');
  await host({ t: 'redact', id: m.id, error: null, mails: 2, phones: 1, rects: [[100, 50, 120, 24], [100, 90, 120, 24], [300, 50, 90, 24]] });
  ok((await get()).length === 3 && (await toast()).startsWith('Już zamazane'), 'drugi raz nie dokłada');
  await p.keyboard.press('Control+z'); ok((await get()).length === 0, 'jeden Ctrl+Z zdejmuje wszystkie');
  await p.keyboard.press('Shift+M'); m = await last('redact'); await p.locator('.ext[data-side="0"]').click();
  await host({ t: 'redact', id: m.id, error: null, mails: 1, phones: 0, rects: [[100, 50, 120, 24]] }); ok((await get())[0].A.X === 300, 'dodane tło w trakcie: rozmycie na właściwym miejscu');
  await p.keyboard.press('Shift+M'); m = await last('redact'); sent = await count('finish'); await p.keyboard.press('Enter');
  await host({ t: 'redact', id: m.id, error: 'Nie udało się' }); ok((await count('finish')) === sent && (await toast()) === 'Nie udało się', 'błąd: Enter nie wysyła niezamazanego');
  await p.keyboard.press('Shift+M'); m = await last('redact');
  await host({ t: 'redact', id: m.id, error: null, mails: 0, phones: 0, rects: [] }); ok((await toast()).startsWith('Nie znalazłem'), 'nic nie znaleziono');

  // ---------- tylko tekst ----------
  await fresh(); await p.locator('#original').click(); await p.locator('#textOnly').click(); await p.waitForTimeout(200); m = await last('state');
  ok(m.textOnly === true && m.original === false, 'tylko tekst wyłącza dołączanie oryginału');
  ok((await p.locator('#ocrText').textContent()) === 'Czytam tekst…', 'widać, że trwa czytanie');
  await host({ t: 'ocr', text: 'Nazwa | Kwota\n<b>Kawa</b>', error: null }); await host({ t: 'tokens', img: 0, txt: 40, total: 40 });
  ok((await p.locator('#ocrText').textContent()) === 'Nazwa | Kwota\n<b>Kawa</b>', 'tekst pokazany dosłownie');
  ok((await p.locator('#tokens').textContent()).includes('bez obrazu') && (await p.locator('#textOnly small').textContent()) === '≈40 tok.', 'tokeny samego tekstu');
  for (const h of [900, 720]) { await p.setViewportSize({ width: 1366, height: h }); await p.waitForTimeout(100);
    ok(await p.evaluate(() => { const r = document.getElementById('rail'); return r.scrollHeight <= r.clientHeight + 1; }), 'cały boczny pasek widoczny przy ' + h + ' px');
    ok(await p.evaluate(() => { const r = document.querySelector('#out').getBoundingClientRect(); return r.bottom <= innerHeight + 1 && document.getElementById('scroll').clientHeight > 150; }), 'panel mieści się przy ' + h + ' px'); }
  await p.screenshot({ path: path.join(__dirname, 'wynik-tekst.png') });
  await p.setViewportSize({ width: 1600, height: 900 });
  await p.keyboard.press('Enter'); ok((await last('finish')).textOnly === true, 'Enter wysyła tryb tylko tekst');
  await host({ t: 'ocr', text: '', error: 'Na tym zrzucie nie widać tekstu – wyślij obraz.' });
  ok(!(await p.evaluate(() => S.textOnly)) && (await toast()).includes('nie widać tekstu'), 'bez tekstu wraca do obrazu');
  await p.locator('#textOnly').click(); await fresh(); ok(!(await p.evaluate(() => S.textOnly)), 'wybór tylko dla jednego zrzutu');
  await fresh({ textOnly: true }); ok(await p.evaluate(() => S.textOnly && document.body.classList.contains('textonly')), 'poprawiany zrzut pamięta wybór');
  ok(errs.length === 0, 'brak błędów JS ' + errs.join(' | '));
  await b.close();
})();
