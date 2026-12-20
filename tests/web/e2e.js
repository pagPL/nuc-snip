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
  await p.evaluate(img => __dispatch({ t: 'init', brand: { title: 'NUC Snip', logo: '' },
    palette: [{hex:'#E5262B',name:'czerwony',status:'do poprawy',key:'R'},{hex:'#F28C18',name:'pomarańczowy',status:'do sprawdzenia',key:'O'},{hex:'#1A9E4B',name:'zielony',status:'OK',key:'G'},{hex:'#1F6FEB',name:'niebieski',status:null,key:'B'},{hex:'#1B1B1B',name:'czarny',status:null,key:'K'}],
    kinds: ['do poprawy','błąd','pytanie','informacja'], kind: 0, projects: [], project: '', title: '',
    settings: { colorStatus: true, compare: true, labels: true, agentSmall: true, lastColor: '#E5262B' },
    image: { url: img, unit: 1, agent: { w: 1568, h: 352 }, annotations: [] }, browse: null }), img);
  await p.waitForTimeout(300);
  const box = await p.locator('#cv').boundingBox();
  const at = (x, y) => [box.x + x * box.width / 1568, box.y + y * box.height / 352];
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
  ok(errs.length === 0, 'brak błędów JS ' + errs.join(' | '));
  await p.screenshot({ path: '' + __dirname + '/wynik.png' });
  await b.close();
})();
