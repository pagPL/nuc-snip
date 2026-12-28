const { chromium } = require('playwright'); const fs = require('fs');
(async () => {
  const b = await chromium.launch(); const p = await b.newPage({ viewport: { width: 1600, height: 900 } });
  const errs = []; p.on('pageerror', e => errs.push(e.message)); p.on('console', m => { if (m.type() === 'error') errs.push(m.text()); });
  await p.addInitScript(() => {
    const ls = []; window.__sent = [];
    window.chrome = { webview: { postMessage: m => window.__sent.push(JSON.parse(JSON.stringify(m))), addEventListener: (t, f) => ls.push(f) } };
    window.__dispatch = d => ls.forEach(f => f({ data: d }));
  });
  await p.goto('file://' + require('path').resolve(__dirname, '../../src/NucSnip/web/editor.html').replace(/\\/g, '/') + '');
  const img = 'data:image/png;base64,' + fs.readFileSync('' + __dirname + '/sample.png').toString('base64');
  const ok = (c, m) => { if (!c) { console.log('FAIL', m); process.exitCode = 1; } else console.log('ok', m); };
  ok((await p.evaluate(() => __sent[0].t)) === 'ready', 'ready');
  await p.evaluate(img => __dispatch({ t: 'init', brand: { title: 'NUC Snip' },
    palette: [{hex:'#E5262B',name:'czerwony',status:'do poprawy',key:'R'},{hex:'#F28C18',name:'pomarańczowy',status:'do sprawdzenia',key:'O'},{hex:'#1A9E4B',name:'zielony',status:'OK',key:'G'},{hex:'#1F6FEB',name:'niebieski',status:null,key:'B'},{hex:'#1B1B1B',name:'czarny',status:null,key:'K'}],
    kinds: ['do poprawy','błąd','pytanie','informacja'], kind: 0, projects: [], project: '', title: '',
    settings: { colorStatus: true, compare: true, labels: true, agentSmall: true, lastColor: '#E5262B' },
    image: { url: img, unit: 1, agent: { w: 1568, h: 352 }, annotations: [] }, browse: null }), img);
  await p.waitForTimeout(300);
  ok((await p.locator('#top img').count()) === 0 && !/NUC Snip/.test(await p.locator('#top').textContent()), 'pod belką okna bez logo i nazwy (są na belce)');
  const box = await p.locator('#cv').boundingBox();
  const at = (x, y) => [box.x + x * box.width / 1568, box.y + y * box.height / 352];
  const focusLastNote = () => p.locator('.note textarea').last().focus();
  const dragTo = async (a, c) => { await p.mouse.move(...at(...a)); await p.mouse.down(); await p.mouse.move(...at(...c), { steps: 5 }); await p.mouse.up(); };
  await p.locator('#stage').focus();
  await dragTo([100, 50], [300, 150]);                 // ramka
  await p.keyboard.type('Popraw to');                  // fokus w polu uwagi
  await p.keyboard.press('Escape');
  await p.keyboard.press('a');
  await p.mouse.move(...at(1300, 100)); await p.mouse.down(); await p.mouse.move(...at(1350, 150), { steps: 3 });
  ok((await p.evaluate(() => draft && draft.Number)) === 2, 'numer widoczny już w trakcie rysowania');
  await p.mouse.up(); await p.keyboard.press('Control+z'); await p.locator('#stage').focus(); await dragTo([800, 100], [1000, 250]);   // strzałka: start = grot
  await p.keyboard.press('Escape');
  await p.keyboard.press('b'); await dragTo([500, 200], [650, 80]);      // dymek
  await p.keyboard.type('ok');
  await p.keyboard.press('Alt+g');                     // zielony dla zaznaczonego
  await p.waitForTimeout(200);
  let items = await p.evaluate(() => S.items);
  ok(items.length === 3, '3 znaczniki');
  ok(items[0].Kind === 0 && items[0].Note === 'Popraw to', 'ramka z uwagą');
  ok(items[1].Kind === 1 && Math.abs(items[1].B.X - 800) < 4 && Math.abs(items[1].A.X - 1000) < 4, 'strzałka: grot w punkcie startu');
  ok(items[2].Kind === 3 && Math.abs(items[2].A.X - 500) < 4 && items[2].Note === 'ok' && items[2].Color === '#1A9E4B', 'dymek: ogonek w starcie, zielony');
  // V: zaznaczona strzałka ma pierwszeństwo przed dymkiem, którego obszar na nią nachodzi
  const hit = await p.evaluate(() => {
    const save = [S.items, S.sel];
    S.items = [{ Kind: 1, A: { X: 100, Y: 300 }, B: { X: 600, Y: 100 }, Color: '#E5262B', Note: '', Number: 1 },
               { Kind: 3, A: { X: 700, Y: 300 }, B: { X: 380, Y: 190 }, Color: '#F28C18', Note: 'dymek', Number: 2 }];
    const onArrow = { X: 350, Y: 200 };           // punkt na linii strzałki, blisko dymka
    S.sel = 0; const a = hitTest(onArrow);
    S.sel = -1; const far = hitTest({ X: 50, Y: 50 });
    const bub = hitTest({ X: 380, Y: 190 });
    [S.items, S.sel] = save; return [a, far, bub];
  });
  ok(hit[0] === 0, 'zaznaczona strzałka wygrywa z dymkiem obok');
  ok(hit[1] === -1, 'klik w puste miejsce nic nie łapie');
  ok(hit[2] === 1, 'środek dymka łapie dymek');
  await p.keyboard.press('Control+z'); items = await p.evaluate(() => S.items);
  ok(items.length === 3 && items[2].Color === '#E5262B', 'Ctrl+Z cofa kolor (także z pola uwagi)');
  await p.keyboard.press('Control+y'); items = await p.evaluate(() => S.items);
  ok(items[2].Color === '#1A9E4B', 'Ctrl+Y ponawia');
  await p.locator('.switch[data-sw=labels]').click();
  ok(await p.evaluate(() => document.body.classList.contains('nolabels')), 'Opisy wyłączone');
  ok((await p.evaluate(() => __sent.filter(m => m.t === 'setting' && m.key === 'labels').pop().value)) === 'false', 'ustawienie wysłane jako tekst');
  await p.locator('#size button[data-v=full]').click();
  await p.waitForTimeout(200);
  await p.keyboard.press('Control+Enter');
  const fin = await p.evaluate(() => __sent.filter(m => m.t === 'finish').pop());
  ok(fin && fin.mode === 'ClaudeCode' && fin.annotations.length === 3 && fin.annotations[0].Number === 1, 'Ctrl+Enter = agent AI, numery');
  ok(fin.annotations.every(a => Number.isInteger(a.A.X) && Number.isInteger(a.B.Y)), 'współrzędne całkowite');
  // jeden numer – wiele wskazań: druga strzałka puszczona na numerze pierwszej
  await p.evaluate(() => { S.items = []; S.undo = []; S.sel = -1; render(); rebuildNotes(); });
  await p.locator('#stage').focus(); await p.keyboard.press('a');
  await dragTo([200, 100], [600, 200]);                          // strzałka 1: grot 200,100, numer 600,200
  await p.keyboard.type('Te same ikony');
  await p.keyboard.press('Escape');
  await dragTo([1000, 80], [1000, 300]);                         // zwykła strzałka 2
  await p.keyboard.press('Escape');
  await p.mouse.move(...at(900, 300)); await p.mouse.down(); await p.mouse.move(...at(605, 204), { steps: 5 });
  ok((await p.evaluate(() => draft.Number)) === 1, 'w trakcie: numer 1 pod kursorem');
  await p.mouse.up();
  items = await p.evaluate(() => S.items);
  ok(items.length === 3 && items[2].Group > 0 && items[2].Group === items[0].Group && !items[1].Group, 'strzałka dołączona do numeru 1');
  ok(items[2].A.X === items[0].A.X && items[2].A.Y === items[0].A.Y, 'numer przyciągnięty do istniejącego');
  ok(items.map(a => a.Number).join() === '1,2,1', 'numery 1,2,1');
  ok((await p.evaluate(() => document.querySelectorAll('.note').length)) === 2, 'jedna uwaga na numer');
  ok((await p.evaluate(() => document.activeElement.value)) === 'Te same ikony', 'fokus w uwadze numeru 1');
  ok((await p.evaluate(() => document.querySelector('.note .meta').textContent)).includes('2 wskazania'), 'opis: 2 wskazania');
  // przesunięcie numeru przesuwa go we wszystkich strzałkach
  await p.keyboard.press('Escape'); await p.keyboard.press('v');
  await dragTo([600, 200], [650, 250]);
  items = await p.evaluate(() => S.items);
  ok(Math.abs(items[0].A.X - 650) < 4 && items[0].A.X === items[2].A.X && Math.abs(items[2].B.X - 900) < 4, 'numer grupy przesuwa się razem');
  await p.keyboard.press('Control+z');
  await p.keyboard.press('Control+z'); items = await p.evaluate(() => S.items);
  ok(items.length === 2 && !items[0].Group, 'Ctrl+Z cofa połączenie');
  await p.keyboard.press('Control+y'); items = await p.evaluate(() => S.items);
  ok(items.length === 3 && items[2].Group === items[0].Group, 'Ctrl+Y ponawia połączenie');
  // Delete pierwszej strzałki: uwaga przechodzi na drugą
  await p.evaluate(() => { S.sel = 0; }); await p.locator('#stage').focus(); await p.keyboard.press('Delete');
  items = await p.evaluate(() => S.items);
  ok(items.length === 2 && items[1].Note === 'Te same ikony' && items[1].Group === 0, 'Delete pierwszej – uwaga zostaje');
  await p.keyboard.press('Control+z');
  await p.keyboard.press('Enter');
  const fin2 = await p.evaluate(() => __sent.filter(m => m.t === 'finish').pop());
  ok(fin2.annotations.length === 3 && fin2.annotations[2].Group === fin2.annotations[0].Group && fin2.annotations[1].Group === 0, 'Group wysyłany do programu');
  await p.screenshot({ path: '' + __dirname + '/wynik-grupa.png' });
  // bezpieczny Enter: w polu opisu Enter (także Ctrl/Shift+Enter) tylko kończy pisanie, wysyła dopiero następny
  const finCount = () => p.evaluate(() => __sent.filter(m => m.t === 'finish').length);
  let before = await finCount();
  await p.evaluate(() => { S.items = []; S.undo = []; S.sel = -1; render(); rebuildNotes(); });
  await p.locator('#stage').focus(); await p.keyboard.press('r'); await dragTo([100, 50], [300, 150]);
  await p.keyboard.type('Przycisk Zapisz');
  for (const k of ['Enter', 'Control+Enter', 'Shift+Enter', 'Control+Shift+Enter']) {
    await focusLastNote(); await p.keyboard.press(k);
    ok((await finCount()) === before && (await p.evaluate(() => document.activeElement.id)) === 'stage', k + ' w opisie – nie wysyła, wraca do rysowania');
  }
  await p.locator('#title').focus(); await p.keyboard.type('zły'); await p.keyboard.press('Enter');
  ok((await finCount()) === before, 'Enter w „o co chodzi” – nie wysyła');
  ok((await p.evaluate(() => S.items[0].Note)) === 'Przycisk Zapisz', 'opis bez nowej linii');
  await p.keyboard.press('Enter');
  ok((await finCount()) === before + 1, 'drugi Enter wysyła');
  // Esc ➜ Zamknij: najpierw świeży stan (szkic w programie), potem cancel
  await focusLastNote(); await p.keyboard.type(' teraz');
  await p.keyboard.press('Escape'); await p.keyboard.press('Escape');
  await p.locator('#mActs .btn.main').click();
  const tail = await p.evaluate(() => __sent.slice(-2));
  ok(tail[0].t === 'state' && tail[0].annotations[0].Note === 'Przycisk Zapisz teraz' && tail[1].t === 'cancel', 'Esc: stan przed zamknięciem');
  // przeglądanie: strzałka przechodzi od razu, bez okienka; zmienione uwagi idą do zapisu (dirty)
  await p.evaluate(img => __dispatch({ t: 'image', image: { url: img, unit: 1, agent: { w: 1568, h: 352 }, annotations: [] }, browse: { index: 0, count: 3 } }), img);
  await p.waitForTimeout(200);
  await p.locator('#stage').focus(); await p.keyboard.press('ArrowRight');
  let st = await p.evaluate(() => __sent.filter(m => m.t === 'step').pop());
  ok(st && st.dir === 1 && st.dirty === false, 'strzałka bez zmian – bez zapisu');
  await p.keyboard.press('r'); await dragTo([100, 50], [300, 150]); await p.keyboard.type('Do zapisu'); await p.keyboard.press('Escape');
  await p.keyboard.press('ArrowLeft');
  st = await p.evaluate(() => __sent.filter(m => m.t === 'step').pop());
  ok(!(await p.evaluate(() => modalOpen())), 'strzałka z uwagami – bez okienka');
  ok(st.dir === -1 && st.dirty === true && st.annotations.length === 1 && st.annotations[0].Note === 'Do zapisu', 'strzałka wysyła uwagi do autozapisu');
  // okienko: Enter = główny przycisk
  await p.keyboard.press('Escape');
  ok(await p.evaluate(() => modalOpen()), 'Esc z uwagami – okienko zamknięcia');
  await p.keyboard.press('Enter');
  ok(!(await p.evaluate(() => modalOpen())) && (await p.evaluate(() => __sent[__sent.length - 1].t)) === 'cancel', 'Enter w okienku = Zamknij');
  // przewijanie: 12 uwag w niskim oknie – zaznaczona uwaga zawsze widoczna
  await p.setViewportSize({ width: 1366, height: 720 });
  await p.evaluate(() => { S.items = []; for (let i = 0; i < 12; i++) S.items.push({ Kind: 0, A: { X: 20 + i * 120, Y: 40 }, B: { X: 120 + i * 120, Y: 140 }, Color: '#E5262B', Note: 'Uwaga ' + (i + 1) + ' – dłuższy opis, który zawija się na dwie linijki', Number: 0 }); S.sel = -1; render(); rebuildNotes(); });
  await p.waitForTimeout(100);
  const visible = i => p.evaluate(i => { const sc = document.getElementById('scroll').getBoundingClientRect(), hd = document.getElementById('notesHead').getBoundingClientRect(), n = document.querySelectorAll('.note')[i].getBoundingClientRect(); return n.top >= hd.bottom - 1 && n.bottom <= sc.bottom + 1; }, i);
  await p.locator('.note textarea').nth(11).focus(); await p.waitForTimeout(150);
  ok(await visible(11), 'uwaga 12 widoczna po wejściu w nią');
  ok((await p.evaluate(() => document.querySelectorAll('.note')[11].querySelector('textarea').clientHeight)) > 30, 'tekst uwagi ma pełną wysokość');
  await p.evaluate(() => { S.sel = 0; syncNoteSel(); }); await p.waitForTimeout(150);
  ok(await visible(0), 'zaznaczenie na obrazku przewija do uwagi 1');
  ok((await p.evaluate(() => document.getElementById('noteCount').textContent)) === '(12)', 'licznik uwag');
  ok((await p.evaluate(() => getComputedStyle(document.querySelector('.grid2')).gridTemplateColumns.split(' ').length)) === 4, 'niskie okno: przyciski w jednym rzędzie');
  await p.screenshot({ path: '' + __dirname + '/wynik-przewijanie.png' });

  // ---------- boczny pasek: kształty, zaznaczanie, wycinki ----------
  await p.setViewportSize({ width: 1600, height: 900 });
  const fresh = async () => { await p.evaluate(img => __dispatch({ t: 'image', image: { url: img, unit: 1, agent: { w: 1568, h: 352 }, annotations: [] } }), img); await p.waitForTimeout(150); box2 = await p.locator('#cv').boundingBox(); await p.locator('#stage').focus(); };
  let box2; const at2 = (x, y) => [box2.x + x * box2.width / 1568, box2.y + y * box2.height / 352];
  const drag2 = async (a, c, key) => { await p.mouse.move(...at2(...a)); if (key) await p.keyboard.down(key); await p.mouse.down(); await p.mouse.move(...at2(...c), { steps: 5 }); await p.mouse.up(); if (key) await p.keyboard.up(key); };
  const get = () => p.evaluate(() => S.items), sel = () => p.evaluate(() => selected());
  const near = (a, x, y) => Math.abs(a.X - x) < 4 && Math.abs(a.Y - y) < 4;
  const px = (x, y) => p.evaluate(([x, y]) => [...ctx.getImageData(x, y, 1, 1).data].slice(0, 3).join(), [x, y]);
  await fresh();
  ok((await p.locator('#top [data-shape], #top [data-rail]').count()) === 0 && (await p.locator('#rail [data-shape]').count()) === 10, 'kształty i zakreślacz z boku, nie na głównym pasku');
  for (const h of [900, 720]) { await p.setViewportSize({ width: 1366, height: h }); ok(await p.evaluate(() => { const r = document.getElementById('rail'); return r.scrollHeight <= r.clientHeight + 1; }), 'cały pasek widoczny bez przewijania przy ' + h + ' px'); }
  await p.setViewportSize({ width: 1600, height: 900 }); await fresh();
  await p.locator('[data-w="5"]').click(); await p.locator('[data-fill="1"]').click(); await p.locator('#rail [data-hex="#7B3FE4"]').click();
  await p.locator('[data-shape="6"]').click(); await drag2([100, 60], [260, 140]);
  await p.locator('[data-shape="12"]').click(); await drag2([400, 60], [560, 120]);
  items = await get();
  ok(items[0].Kind === 6 && items[0].Width === 5 && items[0].Fill === 1 && items[0].Color === '#7B3FE4' && items[0].Number === 0, 'prostokąt: grubość 5, jasne wypełnienie, fioletowy, bez numeru');
  ok(items[1].Kind === 12 && near(items[1].B, 560, 120), 'strzałka bez numeru: grot na końcu');
  ok((await p.locator('.note').count()) === 0 && (await p.evaluate(() => document.activeElement.id)) === 'stage', 'kształt bez napisu nie trafia na listę uwag');
  await p.locator('[data-w="8"]').click(); await p.locator('#rail [data-hex="#1A9E4B"]').click();
  items = await get(); ok(items[1].Width === 8 && items[1].Color === '#1A9E4B' && items[0].Width === 5, 'grubość i kolor zmieniają zaznaczony kształt');
  await p.keyboard.press('Control+z'); await p.keyboard.press('Control+z'); items = await get();
  ok(items.length === 2 && items[1].Width === 5 && items[1].Color === '#7B3FE4', 'Ctrl+Z cofa kolor i grubość osobno');
  for (let i = 1; i <= 8; i++) { await p.keyboard.press(String(i)); ok((await p.evaluate(() => S.tool)) === 5 + i, 'klawisz ' + i + ' = kształt'); }
  // napis na kształcie
  await p.keyboard.press('v'); await p.mouse.dblclick(...at2(180, 100)); await p.keyboard.type('Nowe okno'); await p.keyboard.press('Enter');
  ok((await get())[0].Note === 'Nowe okno' && (await p.locator('.note').count()) === 1, 'dwuklik – napis na kształcie');
  // zaznaczanie kilku, przesuwanie, Shift+klik
  await drag2([60, 30], [620, 180]); ok((await sel()).length === 2, 'przeciągnięcie po pustym zaznacza kilka');
  await drag2([180, 100], [230, 150]); items = await get();
  ok(near(items[0].A, 150, 110) && near(items[1].A, 450, 110), 'zaznaczone przesuwają się razem');
  await p.keyboard.down('Shift'); await p.mouse.click(...at2(230, 150)); await p.keyboard.up('Shift');
  ok((await sel()).join() === '1', 'Shift+klik odejmuje z zaznaczenia');
  // kopiowanie, wklejanie, wycinanie, powielanie
  await p.keyboard.press('Control+a'); await p.keyboard.press('Control+c'); await p.keyboard.press('Control+v'); items = await get();
  ok(items.length === 4 && near(items[2].A, 166, 126) && (await sel()).join() === '2,3', 'Ctrl+C / Ctrl+V: kopie obok, zaznaczone');
  await p.keyboard.press('Control+x'); ok((await get()).length === 2, 'Ctrl+X wycina');
  await p.keyboard.press('Control+v'); ok((await get()).length === 4, 'Ctrl+V po wycięciu');
  await p.keyboard.press('Control+z'); await p.keyboard.press('Control+z'); ok((await get()).length === 4, 'Ctrl+Z przywraca wycięte');
  await p.mouse.click(...at2(1200, 300)); await drag2([230, 150], [700, 250], 'Control'); items = await get();
  ok(items.length === 5 && near(items[4].A, 636, 226), 'Ctrl + przeciągnięcie = kopia');
  await p.keyboard.press('Control+d'); ok((await get()).length === 6, 'Ctrl+D powiela');
  await p.keyboard.press('Delete'); ok((await get()).length === 5, 'Delete usuwa');
  // kopia dwóch strzałek ze wspólnym numerem dostaje własny numer
  await p.evaluate(() => { S.items = [{ Kind: 1, A: { X: 300, Y: 200 }, B: { X: 200, Y: 100 }, Color: '#E5262B', Note: 'wspólna', Group: 1 }, { Kind: 1, A: { X: 300, Y: 200 }, B: { X: 400, Y: 100 }, Color: '#E5262B', Note: '', Group: 1 }]; select(-1); render(); rebuildNotes(); });
  await p.keyboard.press('Control+a'); await p.keyboard.press('Control+c'); await p.keyboard.press('Control+v'); items = await get();
  ok(items.map(a => a.Number).join() === '1,1,2,2' && items[2].Group === items[3].Group && items[2].Group !== items[0].Group && items[2].Note === 'wspólna', 'kopia grupy: nowy wspólny numer');
  // wycinek zrzutu: przeniesienie, kopia, usunięcie
  await fresh(); const src = await p.evaluate(() => { const c = document.createElement('canvas'); c.width = S.w; c.height = S.h; const g = c.getContext('2d'); g.drawImage(S.img, 0, 0); let best = null; for (let y = 20; y < 330; y += 3) for (let x = 20; x < 700; x += 3) { const d = g.getImageData(x, y, 1, 1).data; if (d[0] + d[1] + d[2] > 600) { best = [x, y]; } if (best) return best; } return [100, 100]; });
  const was = await px(...src), r0 = [src[0] - 8, src[1] - 8], r1 = [src[0] + 60, src[1] + 24];
  await p.keyboard.press('w'); await drag2(r0, r1);
  ok(!!(await p.evaluate(() => S.area)) && !(await p.locator('[data-op=cut]').isDisabled()), 'W: zaznaczony kawałek zrzutu, przyciski aktywne');
  await drag2(src, [src[0] + 700, src[1] + 100]); items = await get();
  ok(items.length === 2 && items[0].Kind === 14 && items[1].Kind === 15 && items[1].Data.length > 50 && items[1].From.X === items[0].A.X, 'przeciągnięcie = przeniesienie (dziura + fragment)');
  ok(await p.evaluate(() => S.move && !S.cut), 'po przeniesieniu fragment da się od razu poprawić (V)');
  const dx = items[1].A.X - items[0].A.X, dy = items[1].A.Y - items[0].A.Y;
  await p.mouse.click(...at2(1500, 20));
  ok((await px(src[0] + dx, src[1] + dy)) === was && (await px(...src)) !== was, 'piksele są w nowym miejscu, stare zamalowane tłem');
  await p.keyboard.press('Control+z'); ok((await get()).length === 0 && (await px(...src)) === was, 'jeden Ctrl+Z cofa przeniesienie');
  await p.keyboard.press('w'); await drag2(r0, r1); await drag2(src, [src[0] + 700, src[1] + 100], 'Control');
  ok((await get()).length === 1 && (await px(...src)) === was, 'Ctrl + przeciągnięcie wycinka = kopia, oryginał zostaje');
  await p.keyboard.press('w'); await drag2(r0, r1); await p.keyboard.press('Control+x'); await p.keyboard.press('Control+v');
  ok((await get()).map(a => a.Kind).join() === '15,14,15', 'Ctrl+X, Ctrl+V na wycinku');
  await p.keyboard.press('w'); await drag2([900, 40], [960, 90]); await p.keyboard.press('Escape');
  ok(!(await p.evaluate(() => S.area || modalOpen())), 'Esc odznacza wycinek, nie zamyka');
  await drag2([900, 40], [960, 90]); await p.keyboard.press('Delete'); ok((await get()).length === 4, 'Delete usuwa kawałek zrzutu');
  // rozmycie działa na przeniesionych pikselach, a kopia rozmytego miejsca nie odsłania treści
  await fresh(); await p.keyboard.press('m'); await drag2(r0, r1); await p.mouse.move(...at2(1500, 20));
  const leak = await p.evaluate(([x, y]) => { const r = R(S.items[0]), g = grab(r), c = patches.get(g.data).getContext('2d').getImageData(0, 0, r.w, r.h).data, b = ctx.getImageData(r.x, r.y, r.w, r.h).data; const o = document.createElement('canvas'); o.width = r.w; o.height = r.h; const q = o.getContext('2d'); q.drawImage(S.img, -r.x, -r.y); const s = q.getImageData(0, 0, r.w, r.h).data; let d = 0; for (let i = 0; i < s.length; i++) d += Math.abs(c[i] - s[i]); return d / s.length; }, src);
  ok(leak > 3, 'wycinek z rozmytego miejsca zostaje rozmyty (różnica ' + leak.toFixed(1) + ')');
  await p.keyboard.press('Enter');
  ok((await p.evaluate(() => __sent[__sent.length - 1].t)) === 'finish', 'Enter dalej kopiuje do AI');

  // ---------- łączniki, odwracanie, polilinia, większe tło ----------
  await fresh(); await p.evaluate(() => { S.settings.snap = true; S.route = 0; S.fill = 0; refreshRail(); });
  await p.keyboard.press('1'); await drag2([100, 100], [200, 160]); await drag2([600, 200], [700, 260]);
  await p.locator('[data-route="1"]').click(); ok((await p.evaluate(() => S.tool)) === 12, 'wybór łącznika włącza strzałkę');
  await drag2([204, 134], [596, 226]); items = await get(); let a = items[2];
  ok(a.GlueA === items[0].Id && a.PortA === 1 && a.GlueB === items[1].Id && a.PortB === 3 && near(a.A, 200, 130) && near(a.B, 600, 230), 'końce złapały punkty kształtów');
  const square = q => q.every((v, i) => !i || v.X === q[i - 1].X || v.Y === q[i - 1].Y);
  ok(a.Points.length === 4 && square(a.Points), 'łącznik łamany: same kąty proste');
  await p.keyboard.press('v'); await p.mouse.click(...at2(1500, 20)); await drag2([650, 230], [650, 80]); a = (await get())[2];
  ok(near(a.B, 600, 80) && square(a.Points) && near(a.Points[a.Points.length - 1], 600, 80), 'łącznik idzie za przesuwanym kształtem');
  await p.evaluate(() => { select(2); render(); hint(); }); await p.keyboard.press('o'); a = (await get())[2];
  ok(near(a.A, 600, 80) && near(a.B, 200, 130) && a.PortA === 3 && a.PortB === 1, 'O odwraca strzałkę razem z przyczepieniem');
  await p.locator('[data-op=reverse]').click(); a = (await get())[2]; ok(near(a.B, 600, 80), 'przycisk odwraca z powrotem');
  await p.locator('[data-route="2"]').click(); a = (await get())[2]; ok((await p.evaluate(() => S.move)) && a.Route === 2 && a.Points.length === 4 && a.Points[1].X > a.A.X, 'zmiana na łuk na zaznaczonej strzałce');
  await p.keyboard.press('Control+a'); await p.keyboard.press('Control+c'); await p.keyboard.press('Control+v'); items = await get();
  ok(items[5].GlueA === items[3].Id && items[3].Id !== items[0].Id && items[5].A.X === items[3].B.X, 'kopia: łącznik trzyma się skopiowanych kształtów');
  await p.keyboard.press('Control+z'); await p.evaluate(() => { select(0); }); await p.keyboard.press('Delete'); a = (await get())[1];
  ok(!a.GlueA && a.GlueB && near(a.A, 200, 130), 'usunięty kształt puszcza strzałkę, strzałka zostaje');
  await drag2([204, 130], [300, 300]); a = (await get())[1]; ok(near(a.A, 300, 300), 'koniec łącznika da się przeciągnąć');
  await fresh(); await p.keyboard.press('1'); await drag2([100, 100], [200, 160]); await p.keyboard.press('a'); await drag2([204, 134], [400, 300]); a = (await get())[1];
  ok(a.GlueB > 0 && near(a.B, 200, 130) && near(a.A, 400, 300), 'strzałka z numerem: grot łapie się kształtu'); await p.keyboard.press('Escape');
  await p.keyboard.press('g'); ok((await p.evaluate(() => __sent.filter(m => m.key === 'snap').pop().value)) === 'false', 'G wyłącza przyciąganie, ustawienie zapisane');
  await p.locator('[data-route="0"]').click(); await drag2([204, 134], [400, 60]); a = (await get())[2]; ok(!a.GlueA && near(a.A, 204, 134), 'wyłączone: nic nie łapie');
  await p.keyboard.press('g');
  // łącznik nie odpina się, gdy ruszamy oba kształty po kolei – także łapiąc kształt tuż przy grocie albo samą linię (Kamila 25.12)
  for (const how of ['zaznaczony łącznik', 'bez zaznaczenia']) for (const route of [0, 1, 2]) {
    await fresh(); await p.evaluate(r => { S.route = r; S.fill = 0; S.settings.snap = true; refreshRail(); }, 0);
    await p.keyboard.press('4'); await drag2([200, 100], [400, 240]); await p.keyboard.press('1'); await drag2([900, 60], [1100, 160]);
    await p.locator('[data-route="' + route + '"]').click(); await drag2([904, 110], [404, 170]); await p.keyboard.press('v');
    if (how !== 'zaznaczony łącznik') await p.mouse.click(...at2(1500, 330));
    const glued = async m => { const [s, t, c] = await get(); ok(c.GlueA === t.Id && c.GlueB === s.Id && near(c.B, s.B.X, (s.A.Y + s.B.Y) / 2) && near(c.A, t.A.X, (t.A.Y + t.B.Y) / 2), 'łącznik ' + route + ', ' + how + ': ' + m); };
    await glued('na starcie');
    await drag2([1000, 110], [1050, 200]); await glued('po ruszeniu pierwszego kształtu');
    await drag2([300, 170], [340, 150]); await glued('po ruszeniu drugiego');
    if (how !== 'zaznaczony łącznik') await p.mouse.click(...at2(1500, 330)); else await p.evaluate(() => { select(2); render(); });
    let s = (await get())[0]; await drag2([s.B.X - 6, (s.A.Y + s.B.Y) / 2], [s.B.X + 40, (s.A.Y + s.B.Y) / 2 + 30]); await glued('kształt złapany tuż przy grocie');
    const m = await p.evaluate(() => middleOf(S.items[2])); await p.mouse.click(...at2(1500, 330)); await drag2([m.X, m.Y], [m.X + 60, m.Y + 50]); await glued('przeciągnięta sama linia');
    await p.keyboard.press('Control+z'); await p.evaluate(() => { select(2); render(); }); s = (await get())[0];
    await drag2([s.B.X + 5, (s.A.Y + s.B.Y) / 2], [s.B.X + 120, 320]); ok(!(await get())[2].GlueB && (await get())[2].GlueA > 0, 'łącznik ' + route + ', ' + how + ': koniec przeciągnięty dalej odpina się');
  }
  // typ następnego łącznika nie zmienia właśnie narysowanego (Kamila 26.12)
  await fresh(); await p.evaluate(() => { S.settings.snap = S.settings.hops = true; S.route = 0; S.fill = 0; }); const kinds = async () => (await get()).map(x => x.Route || 0).join();
  await p.keyboard.press('7'); await p.locator('[data-route="0"]').click(); await drag2([100, 100], [300, 140]);
  await p.locator('[data-route="1"]').click(); ok((await kinds()) === '0' && (await p.evaluate(() => S.tool)) === 12, 'wybór typu nie zmienia narysowanego łącznika');
  await drag2([100, 200], [300, 260]); await p.locator('[data-route="2"]').click(); await drag2([100, 280], [300, 320]); ok((await kinds()) === '0,1,2', 'każdy łącznik ma swój typ');
  await p.keyboard.press('v'); await p.mouse.click(...at2(200, 120)); await p.locator('[data-route="2"]').click(); ok((await kinds()) === '2,1,2', 'w trybie Zaznacz typ zmienia się na zaznaczonym');
  ok((await p.evaluate(() => S.route)) === 2, 'typ następnego bez zmian');
  // mostki
  await fresh(); await p.evaluate(() => { S.items = [
    { Kind: 6, Id: 1, A: { X: 100, Y: 100 }, B: { X: 200, Y: 160 } }, { Kind: 6, Id: 2, A: { X: 600, Y: 100 }, B: { X: 700, Y: 160 } },
    { Kind: 6, Id: 3, A: { X: 350, Y: 10 }, B: { X: 450, Y: 50 } }, { Kind: 6, Id: 4, A: { X: 350, Y: 280 }, B: { X: 450, Y: 330 } },
    { Kind: 12, GlueA: 1, PortA: 1, GlueB: 2, PortB: 3, A: {}, B: {} }, { Kind: 12, GlueA: 3, PortA: 2, GlueB: 4, PortB: 0, A: {}, B: {}, Route: 1 }].map(a => ({ Color: '#E5262B', Note: '', Number: 0, ...a })); select(-1); render(); rebuildNotes(); });
  items = await get(); ok(items[4].Hops && items[4].Hops.length === 2 && items[4].Hops[0] < 200 && items[4].Hops[1] > 200 && !items[5].Hops, 'pozioma linia omija pionową jednym mostkiem');
  ok((await px(400, 130 - Math.round((items[4].Hops[1] - items[4].Hops[0]) / 2))) === '229,38,43' && (await px(394, 130)) !== '229,38,43', 'mostek narysowany łukiem w górę, linia przerwana');
  await p.evaluate(() => { S.items[5].Color = '#1A9E4B'; render(); });
  ok((await px(400, 130 - Math.round((items[4].Hops[1] - items[4].Hops[0]) / 2))) === '229,38,43' && (await px(400, 200)) === '26,158,75', 'półokrąg jest nad linią narysowaną później');
  await p.locator('[data-hops]').click(); ok(!(await get())[4].Hops && (await p.evaluate(() => __sent.filter(m => m.key === 'hops').pop().value)) === 'false', 'włącznik mostków, zapamiętany'); await p.locator('[data-hops]').click();
  await p.evaluate(() => { S.items[2].A.X += 400; S.items[2].B.X += 400; S.items[3].A.X += 400; S.items[3].B.X += 400; render(); }); ok(!(await get())[4].Hops, 'po rozsunięciu mostek znika');
  await p.evaluate(() => { S.items = [[100, 100, 300, 300], [300, 100, 100, 300]].map(v => ({ Kind: 11, A: { X: v[0], Y: v[1] }, B: { X: v[2], Y: v[3] }, Color: '#E5262B', Note: '' })); render(); }); ok(!(await get()).some(x => x.Hops), 'zwykły krzyżyk z dwóch linii bez mostka');
  // trasy: żadna nie przecina połączonych kształtów i nie zawraca – wszystkie pary punktów, różne położenia
  const bad = await p.evaluate(() => { let n = 0; for (const [x, y] of [[400, 0], [-400, 60], [0, 200], [30, -200], [250, 160], [130, 10]]) for (let i = 0; i < 4; i++) for (let j = 0; j < 4; j++) {
    const s = { Kind: 6, Id: 1, A: { X: 700, Y: 300 }, B: { X: 800, Y: 360 } }, t = { Kind: 6, Id: 2, A: { X: 700 + x, Y: 300 + y }, B: { X: 800 + x, Y: 360 + y } }, a = { Kind: 12, Route: 1, GlueA: 1, PortA: i, GlueB: 2, PortB: j, A: {}, B: {} };
    layout([s, t, a]); const q = a.Points; for (let k = 1; k < q.length; k++) { if (q[k].X !== q[k - 1].X && q[k].Y !== q[k - 1].Y) n++; for (const r of [R(s), R(t)]) { const mx = (q[k].X + q[k - 1].X) / 2, my = (q[k].Y + q[k - 1].Y) / 2; if (mx > r.x + 1 && mx < r.x + r.w - 1 && my > r.y + 1 && my < r.y + r.h - 1) n++; } } } return n; });
  ok(bad === 0, 'trasy łamane omijają kształty (błędów: ' + bad + ')');
  // polilinia
  await fresh(); const click = (x, y) => p.mouse.click(...at2(x, y));
  await p.keyboard.press('9'); await click(100, 100); await click(300, 100); await click(300, 250); await click(500, 300); await p.keyboard.press('Backspace');
  await p.mouse.move(...at2(150, 280)); await p.keyboard.press('Enter'); items = await get();
  ok(items.length === 1 && items[0].Kind === 16 && items[0].Points.length === 3 && !items[0].Closed, 'polilinia: Backspace cofa punkt, Enter kończy i nie wysyła');
  await click(700, 100); await click(900, 100); await click(900, 300); await click(703, 102); items = await get();
  ok(items.length === 2 && items[1].Closed && items[1].Points.length === 3, 'klik w pierwszy punkt zamyka wygrodzenie');
  await p.locator('[data-fill="1"]').click(); ok((await get())[1].Fill === 1, 'wypełnienie zamkniętej polilinii');
  await click(1000, 100); await p.mouse.dblclick(...at2(1200, 200)); items = await get(); ok(items.length === 3 && items[2].Points.length === 2, 'dwuklik kończy');
  await click(1300, 100); await click(1400, 100); await p.keyboard.press('Escape'); ok((await get()).length === 3 && !(await p.evaluate(() => modalOpen() || draft)), 'Esc porzuca niedokończoną');
  await p.keyboard.press('v'); await p.evaluate(() => { select(0); render(); }); await drag2([300, 250], [350, 280]); ok(near((await get())[0].Points[2], 350, 280), 'wierzchołek da się przesunąć');
  // większe tło
  const zoom0 = await p.evaluate(() => S.zoom), pt = (await get())[0].Points[0], size0 = await p.evaluate(() => [S.w, S.h]);
  await p.locator('.ext[data-side="0"]').click(); items = await get();
  ok((await p.evaluate(() => S.w)) === size0[0] + 200 && items[0].Points[0].X === pt.X + 200 && items[1].Closed, 'plus z lewej: szersze tło, rysunek zostaje na swoim miejscu na zrzucie');
  ok((await px(5, 5)) === '255,255,255' && (await p.evaluate(() => S.zoom)) === zoom0, 'nowe miejsce białe, powiększenie bez zmian');
  await p.locator('#rail [title^="Większe tło"]').click(); ok((await p.evaluate(() => S.ext.join())) === '400,200,200,200', 'większe tło dookoła');
  await p.keyboard.press('Control+z'); await p.keyboard.press('Control+z');
  ok((await p.evaluate(() => S.w)) === size0[0] && (await get())[0].Points[0].X === pt.X, 'Ctrl+Z cofa dodane tło');
  await p.keyboard.press('Control+y'); await p.waitForTimeout(200);
  ok((await p.evaluate(() => __sent.filter(m => m.t === 'state').pop().pad.join())) === '200,0,0,0', 'program dostaje wielkość tła');
  await p.locator('.ext[data-side="0"]').click({ modifiers: ['Shift'] }); ok((await p.evaluate(() => S.w)) === size0[0], 'Shift + plus zabiera miejsce');
  // dołącz oryginał: tylko ten zrzut, domyślnie wyłączone (Kamila 26.12)
  const orig = () => p.evaluate(() => [S.original, document.querySelector('#original').classList.contains('on')].join()), lastState = () => p.evaluate(() => __sent.filter(m => m.t === 'state').pop().original);
  ok((await orig()) === 'false,false' && (await lastState()) === false, 'oryginał domyślnie wyłączony');
  await p.locator('#original').click(); await p.waitForTimeout(200);
  ok((await orig()) === 'true,true' && (await lastState()) === true && /\+ ≈\d+ tok/.test(await p.locator('#original small').textContent()), 'włączony oryginał trafia do programu, widać koszt');
  await p.keyboard.press('Enter'); ok((await p.evaluate(() => { const m = __sent[__sent.length - 1]; return m.t + m.mode + m.original; })) === 'finishChattrue', 'Enter po włączeniu kopiuje, nie przełącza z powrotem');
  await p.screenshot({ path: __dirname + '/wynik-oryginal.png' });
  await p.evaluate(img => __dispatch({ t: 'image', image: { url: img, unit: 1, agent: { w: 1568, h: 352 }, annotations: [] }, title: '', kind: 0, original: false, browse: null }), img); await p.waitForTimeout(200);
  ok((await orig()) === 'false,false', 'następne zdjęcie: znowu wyłączone');
  ok(errs.length === 0, 'brak błędów JS ' + errs.join(' | '));
  await p.screenshot({ path: '' + __dirname + '/wynik.png' });
  await b.close();
})();
