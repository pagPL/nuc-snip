// Schematy: rozgałęzienia łączników z kropką, kopiowanie stylu, wyrównywanie i linie pomocnicze, grupy, opis na łączniku.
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
  const ok = (c, m) => { if (!c) { console.log('FAIL', m); process.exitCode = 1; } else console.log('ok', m); };
  const W = 1500, H = 700; let box; const at = (x, y) => [box.x + x * box.width / W, box.y + y * box.height / H];
  const RED = '#E5262B', GREEN = '#1A9E4B';
  /** Czysta kartka z podanymi elementami. */
  const page = async items => {
    await p.evaluate(() => __dispatch({ t: 'clear' }));
    await p.evaluate(([W, H, items, RED]) => {
      const c = document.createElement('canvas'); c.width = W; c.height = H; const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, W, H);
      __dispatch({ t: 'init', brand: { title: 'NUC Snip' }, palette: [{ hex: RED, name: 'czerwony', status: 'do poprawy', key: 'R' }, { hex: '#1A9E4B', name: 'zielony', status: 'OK', key: 'G' }], kinds: ['do poprawy'], kind: 0, projects: [], project: '', title: '',
        settings: { colorStatus: true, compare: true, labels: true, agentSmall: true, snap: true, hops: true, lastColor: RED },
        image: { url: c.toDataURL(), unit: 1, agent: { w: W, h: H }, annotations: (items || []).map(a => ({ Color: RED, Note: '', Number: 0, ...a })) }, browse: null });
    }, [W, H, items, RED]);
    await p.waitForTimeout(200); await p.evaluate(() => { S.route = 0; S.ends = 12; S.fill = 0; S.width = 3; }); box = await p.locator('#cv').boundingBox(); await p.locator('#stage').focus();
  };
  const drag = async (...pts) => { await p.mouse.move(...at(...pts[0])); await p.mouse.down(); for (const q of pts.slice(1)) await p.mouse.move(...at(...q), { steps: 8 }); await p.mouse.up(); };
  const click = (x, y, o) => p.mouse.click(...at(x, y), o), get = () => p.evaluate(() => S.items), sel = () => p.evaluate(() => selected().slice().sort((a, b) => a - b).join());
  const px = (x, y) => p.evaluate(([x, y]) => [...ctx.getImageData(x, y, 1, 1).data].slice(0, 3).join(), [x, y]);
  const near = (q, x, y, d = 2) => Math.abs(q.X - x) <= d && Math.abs(q.Y - y) <= d, square = q => q.every((v, i) => !i || v.X === q[i - 1].X || v.Y === q[i - 1].Y);
  const R = (x, y, w, h, m) => ({ Kind: 6, A: { X: x, Y: y }, B: { X: x + w, Y: y + h }, ...m }), L = (x, y, x2, y2, m) => ({ Kind: 12, A: { X: x, Y: y }, B: { X: x2, Y: y2 }, ...m });
  const key = k => p.keyboard.press(k);

  // ---------- rozgałęzienia ----------
  const base = () => [R(100, 100, 100, 60, { Id: 1 }), R(900, 100, 100, 60, { Id: 2 }), R(450, 400, 100, 60), { Kind: 12, GlueA: 1, PortA: 1, GlueB: 2, PortB: 3, A: { X: 200, Y: 130 }, B: { X: 900, Y: 130 } }];
  for (const route of [0, 1, 2]) {
    await page(base()); await p.locator('[data-route="' + route + '"]').click();
    await drag([504, 133], [497, 395]); let it = await get(), a = it[4];
    ok(a && a.GlueA === it[3].Id && a.AtA > 0 && a.PortA === undefined && a.GlueB === it[2].Id && a.PortB === 0, 'trasa ' + route + ': odgałęzienie trzyma się łącznika i bloku');
    ok(near(a.A, 500, 130, 0) && (!a.Points || a.Points.every(q => q.X === 500)), 'trasa ' + route + ': mała różnica wyrównana, odgałęzienie proste');
    await p.evaluate(() => { select(-1); render(); });
    ok((await px(503, 133)) === '229,38,43' && (await px(500, 137)) === '229,38,43' && !it[3].Hops && !a.Hops, 'trasa ' + route + ': kropka, bez mostka');
    await key('v'); await click(1400, 650); await drag([950, 130], [950, 300]); it = await get(); a = it[4];
    const ends = await p.evaluate(() => { const w = pathOf(S.items[3]), q = S.items[4].A; return Math.min(...w.slice(1).map((v, i) => segDist(q, w[i], v))); });
    ok(ends <= 1 && a.AtA > 0, 'trasa ' + route + ': kropka idzie za łącznikiem');
    const m = await p.evaluate(() => __sent.filter(m => m.t === 'state').length); await p.waitForTimeout(200);
    ok((await p.evaluate(() => __sent.filter(m => m.t === 'state').pop().annotations[4].AtA)) === a.AtA && m >= 0, 'trasa ' + route + ': zapis trafia do programu');
  }
  await page(base()); await p.locator('[data-route="1"]').click(); await drag([300, 130], [450, 430]); let it = await get();
  ok(it[4].Points.length === 3 && square(it[4].Points) && it[4].Points[1].X === 300, 'łamane odgałęzienie wychodzi z łącznika pod kątem prostym');
  await drag([600, 130], [800, 130]); it = await get(); ok(it[5].AtA > 0 && it[5].AtB > 0 && it[5].GlueA === it[5].GlueB && square(it[5].Points) && it[5].Points.some(q => q.Y !== 130), 'obejście: oba końce na tym samym łączniku');
  await drag([300, 300], [700, 300]); it = await get(); ok(it[6].AtA > 0 && it[6].GlueA === it[4].Id, 'odgałęzienie od odgałęzienia');
  await key('v'); await click(1400, 650); await p.evaluate(() => { select(3); render(); }); await key('o'); let t = await get();
  ok(near(t[4].A, it[4].A.X, it[4].A.Y) && t[3].GlueA === 2, 'odwrócenie łącznika nie rusza kropek'); await key('Control+z');
  await p.evaluate(() => { select(4); render(); }); await drag([300, 130], [400, 134]); t = await get(); ok(near(t[4].A, 400, 130) && t[4].AtA > 0, 'kropka daje się przesunąć po łączniku');
  await drag([400, 130], [400, 220]); t = await get(); ok(!t[4].AtA && !t[4].GlueA && near(t[4].A, 400, 220), 'odciągnięta dalej odpina się');
  await key('Control+z'); await p.evaluate(() => { select(3); render(); }); await key('Delete'); t = await get(); ok(!t[3].AtA && t[3].GlueB && near(t[3].A, 400, 130), 'usunięty łącznik puszcza odgałęzienie, linia zostaje');
  // pętla: A na B, więc B nie stanie na A
  await page([L(100, 100, 700, 100), L(100, 300, 700, 300)]); await key('v'); await p.evaluate(() => { select(1); render(); }); await drag([700, 300], [400, 102]); t = await get(); ok(t[1].AtB > 0, 'koniec gotowej strzałki łapie inną linię');
  await p.evaluate(() => { select(0); render(); }); const mid = await p.evaluate(() => middleOf(S.items[1])); await drag([700, 100], [mid.X, mid.Y]); t = await get(); ok(!t[0].AtB, 'linie nie mogą trzymać się siebie nawzajem');
  // mostek i kropka na jednym łączniku; kropka nie znika pod mostkiem
  await page([...base(), R(650, 20, 60, 30, { Id: 7 }), R(650, 300, 60, 30, { Id: 8 }), { Kind: 12, GlueA: 7, PortA: 2, GlueB: 8, PortB: 0, A: {}, B: {} }]); await key('7'); await drag([500, 130], [500, 398]); t = await get();
  ok(t[3].Hops && t[3].Hops.length === 2 && t[7].AtA > 0, 'mostek tam, gdzie linie się mijają, kropka tam, gdzie się łączą');
  await p.evaluate(() => { S.items[7].AtA = 688000; render(); }); t = await get(); ok(!t[3].Hops, 'mostek nie wchodzi na kropkę');
  // kopia, strzałka z numerem, wyłączone przyciąganie
  await page(base()); await key('7'); await drag([500, 130], [500, 398]); await key('Control+a'); await key('Control+d'); t = await get(); ok(t[9].GlueA === t[8].Id && t[8].Id !== t[3].Id && t[9].AtA === t[4].AtA, 'kopia układu: odgałęzienie trzyma się kopii');
  await page(base()); await key('a'); await drag([600, 130], [600, 250]); t = await get(); ok(t[4].Kind === 1 && !t[4].GlueB && !t[4].AtB, 'strzałka z numerem tylko wskazuje, bez kropki'); await key('Escape');
  await key('g'); await key('7'); await drag([700, 131], [700, 300]); t = await get(); ok(!t[5].AtA, 'przyciąganie wyłączone: bez rozgałęzień');

  // ---------- pasek: pełny kolor tylko dla aktywnego narzędzia (Kamila 28.12) ----------
  await page(base()); await p.evaluate(() => { S.route = 1; });
  const full = () => p.evaluate(() => { const c = document.createElement('i'); c.style.background = 'var(--accent)'; document.body.append(c); const v = getComputedStyle(c).backgroundColor; c.remove();
    return [...document.querySelectorAll('#rail .rb, #rail .rw')].filter(b => getComputedStyle(b).backgroundColor === v).map(b => b.title.split(/ \(| – /)[0]).join(); });
  const route = () => p.evaluate(() => [...document.querySelectorAll('#rail [data-route].on')].map(b => b.dataset.route).join());
  const rest = () => p.waitForTimeout(250);                          // tło przycisku zmienia się płynnie
  await key('v'); await rest(); ok((await full()) === 'Zaznacz i przesuń' && (await route()) === '', 'V: świeci tylko Zaznacz, żaden łącznik: ' + await full());
  await click(300, 130); await rest(); ok((await full()) === 'Zaznacz i przesuń' && (await route()) === '0', 'zaznaczony łącznik: widać jego typ, bez pełnego koloru');
  await key('7'); await rest(); ok((await full()) === 'Strzałka bez numeru' && (await route()) === '', 'strzałka z Kształtów: świeci tylko ona');
  await p.locator('[data-route="1"]').click(); await p.mouse.move(5, 5); await rest(); ok((await full()) === 'Łącznik łamany' && (await p.evaluate(() => !document.querySelector('#rail [data-shape].on'))), 'łącznik: świeci tylko on, strzałka z Kształtów nie: ' + await full());
  // groty na obu końcach
  await p.locator('[data-ends="13"]').click(); await drag([300, 400], [420, 250]); let e = (await get())[4]; ok(e.Kind === 13 && e.Route === 1 && e.Points.length > 2, 'łamany łącznik z grotami na obu końcach');
  await p.locator('[data-route="2"]').click(); await drag([600, 600], [800, 500]); e = (await get())[5]; ok(e.Kind === 13 && e.Route === 2, 'zmiana typu nie gubi grotów');
  await key('v'); await click(300, 130); await p.locator('[data-ends="13"]').click(); e = (await get())[3]; ok(e.Kind === 13 && e.GlueA === 1 && e.GlueB === 2, 'gotowy łącznik: groty na obu końcach, dalej przyczepiony');
  await p.locator('[data-ends="11"]').click(); ok((await get())[3].Kind === 11, 'gotowy łącznik bez grotów'); await key('Control+z'); ok((await get())[3].Kind === 13, 'cofnięcie grotów');
  await key('7'); await drag([1000, 600], [1200, 500]); ok(!(await get())[6].Route, 'strzałka z Kształtów jest prosta');
  await p.locator('[data-route="1"]').click(); await key('k'); await key('Escape'); ok(await p.evaluate(() => wiring()), 'po próbniku wraca łącznik');
  await key('1'); await rest(); ok((await full()) === 'Prostokąt' && (await route()) === '', 'prostokąt: żaden łącznik');
  ok(await p.evaluate(() => document.querySelector('#rail [data-snap]').classList.contains('on')), 'włączony magnes dalej widoczny');

  // ---------- opis na łączniku ----------
  await page(base()); await key('7'); await drag([550, 130], [500, 398]); await key('v'); await p.mouse.dblclick(...at(300, 130)); await p.keyboard.type('4–20 mA'); await key('Escape'); t = await get();
  ok(t[3].Note === '4–20 mA' && t[3].LabelAt > 0, 'dwuklik na łączniku – opis sygnału'); ok((await px(550, 130)) === '229,38,43', 'opis nie zasłania kropki');

  // ---------- kopiowanie stylu ----------
  const styled = () => [R(100, 100, 100, 60, { Color: GREEN, Width: 8, Fill: 1 }), R(400, 100, 100, 60), L(100, 300, 400, 300), { Kind: 0, A: { X: 700, Y: 100 }, B: { X: 800, Y: 200 } }, { Kind: 5, A: { X: 700, Y: 300 }, B: { X: 800, Y: 400 } }];
  await page(styled()); await key('v'); await click(100, 130); await p.locator('[data-rail=paint]').click();
  ok(await p.evaluate(() => S.paint && document.querySelector('[data-rail=paint]').classList.contains('on') && !document.querySelector('[data-rail=select]').classList.contains('on')), 'pędzel włączony');
  await click(400, 130); t = await get(); ok(t[1].Color === GREEN && t[1].Width === 8 && t[1].Fill === 1, 'pędzel: kolor, grubość i wypełnienie'); ok(!(await p.evaluate(() => S.paint)) && (await sel()) === '1', 'jeden klik = jeden obiekt');
  await key('Control+z'); t = await get(); ok(t[1].Color === RED && !t[1].Width, 'Ctrl+Z cofa styl jednym krokiem');
  await click(100, 130); await p.locator('[data-rail=paint]').dblclick(); await click(250, 300); await click(700, 150); await click(750, 350); t = await get();
  ok(t[2].Color === GREEN && t[2].Width === 8 && !t[2].Fill && t[3].Color === GREEN && t[3].Width === 8 && t[4].Color === RED, 'dwuklik: wiele obiektów, rozmycie bez zmian');
  await key('Escape'); ok(!(await p.evaluate(() => S.paint || modalOpen())), 'Esc kończy pędzel, nie zamyka edytora');
  await page(styled()); await key('v'); await p.locator('[data-rail=paint]').click(); await click(100, 130); await click(400, 130); ok((await get())[1].Color === GREEN, 'bez zaznaczenia: pierwszy klik bierze wzór');
  await page(styled()); await key('v'); await click(100, 130); await key('Control+Shift+C'); await p.evaluate(() => { select(2, [1, 2]); render(); }); await key('Control+Shift+V'); t = await get();
  ok(t[1].Color === GREEN && t[2].Width === 8 && t.length === 5 && (await sel()) === '1,2', 'Ctrl+Shift+C / V na kilku naraz');

  // ---------- wyrównywanie ----------
  const three = () => [R(100, 100, 100, 60), R(300, 140, 80, 40), R(700, 90, 120, 100)];
  const arr = k => p.locator('[data-arr=' + k + ']').click();
  await page(three()); ok(!(await p.locator('#arrange').isVisible()), 'pasek układu schowany'); await key('Control+a'); ok(await p.locator('#arrange').isVisible(), 'pasek układu przy kilku zaznaczonych');
  await arr('al4'); t = await get(); ok(t.every(a => (a.A.Y + a.B.Y) / 2 === 140), 'środki w poziomie'); await arr('sp0'); t = await get();
  ok(t[1].A.X - t[0].B.X === t[2].A.X - t[1].B.X && t[0].A.X === 100 && t[2].B.X === 820 && t[1].B.X - t[1].A.X === 80, 'równe odstępy, skrajne stoją'); ok((await sel()) === '0,1,2', 'zaznaczenie zostaje');
  await arr('al0'); t = await get(); ok(t.every(a => a.A.X === 100), 'do lewej'); await key('Control+z'); await key('Control+z'); await key('Control+z'); ok((await get())[1].A.Y === 140 && (await get())[1].A.X === 300, 'każdy krok cofany osobno');
  await key('Control+a'); await arr('al2'); ok((await get()).every(a => a.B.X === 820), 'do prawej'); await arr('al3'); ok((await get()).every(a => a.A.Y === 90), 'do góry'); await arr('al5'); ok((await get()).every(a => a.B.Y === 190), 'do dołu'); await arr('al1'); ok((await get()).every(a => a.A.X + a.B.X === 1520), 'środki w pionie');
  // linie pomocnicze
  await page([R(100, 100, 100, 60), R(300, 300, 100, 60)]); await key('v'); await click(1400, 650); const guide = () => p.evaluate(() => !!guides);
  await p.mouse.move(...at(350, 330)); await p.mouse.down(); await p.mouse.move(...at(400, 230), { steps: 8 }); await p.mouse.move(...at(351, 134), { steps: 8 });
  ok((await guide()) && (await get())[1].A.Y === 100 && (await p.evaluate(() => { const d = ctx.getImageData(210, 100, 80, 1).data; return d.some((v, i) => i % 4 === 1 && v < 160); })), 'blok łapie wysokość sąsiada, widać linię'); await p.mouse.move(...at(351, 145), { steps: 4 }); ok((await get())[1].A.Y !== 100, 'dalej puszcza'); await p.mouse.move(...at(351, 133), { steps: 4 }); await p.mouse.up();
  t = await get(); ok(t[1].A.Y === 100 && !(await guide()), 'po puszczeniu stoi równo, linia znika');
  await page([R(100, 100, 100, 60), R(300, 100, 100, 60), R(620, 104, 100, 60)]); await key('v'); await click(1400, 650); await drag([670, 134], [553, 133]); t = await get(); ok(t[2].A.X === 500 && t[2].A.Y === 100, 'za rzędem: ten sam odstęp');
  await page([R(100, 100, 100, 60), R(600, 100, 100, 60), R(320, 300, 100, 60)]); await key('v'); await click(1400, 650); await drag([370, 330], [398, 133]); t = await get(); ok(t[2].A.X === 350, 'między dwoma: równe odstępy');
  await key('g'); await drag([400, 130], [403, 135]); t = await get(); ok(t[2].A.X === 353 && t[2].A.Y === 105, 'G wyłącza linie pomocnicze');

  // ---------- grupy ----------
  await page([R(100, 100, 100, 60, { Id: 1 }), R(400, 100, 100, 60, { Id: 2 }), { Kind: 12, GlueA: 1, PortA: 1, GlueB: 2, PortB: 3, A: {}, B: {} }, R(900, 500, 100, 60)]); await key('v');
  await p.evaluate(() => { select(2, [0, 1, 2]); render(); }); await key('Control+g'); t = await get(); ok(t[0].Cluster > 0 && t[1].Cluster === t[0].Cluster && t[2].Cluster === t[0].Cluster && !t[3].Cluster, 'Ctrl+G grupuje');
  await click(1400, 650); await click(100, 130); ok((await sel()) === '0,1,2', 'klik zaznacza całą grupę'); await click(1400, 650); await drag([100, 130], [200, 330]); t = await get();
  ok(t[0].A.X === 200 && t[1].A.X === 500 && t[1].A.Y === 300 && t[2].A.X === 300 && t[3].A.X === 900, 'cały układ jedzie razem');
  await click(200, 330); ok((await sel()) === '0', 'drugi klik wybiera jeden element'); await drag([200, 330], [150, 420]); t = await get(); ok(t[0].A.X !== 200 && t[1].A.X === 500 && t[0].Cluster > 0, 'wybrany element rusza się sam');
  await click(1400, 650); await click(500, 330); await key('Control+d'); t = await get(); ok(t.length === 7 && t[4].Cluster > 0 && t[4].Cluster !== t[0].Cluster && t[5].Cluster === t[4].Cluster, 'kopia grupy to osobna grupa');
  await p.keyboard.down('Shift'); await click(900, 530); await p.keyboard.up('Shift'); ok((await sel()) === '3,4,5,6', 'Shift dokłada blok do grupy'); const gap = t[5].A.X - t[4].A.X; await arr('al0'); t = await get();
  ok(t[5].A.X - t[4].A.X === gap && t[3].A.X === Math.min(t[4].A.X, t[5].A.X), 'wyrównanie traktuje grupę jak jeden blok');
  await click(1400, 650); await p.evaluate(() => { const i = 4; select(i, clusterOf(i)); render(); hint(); }); await key('Control+Shift+G'); t = await get(); ok(!t[4].Cluster && t[0].Cluster > 0, 'Ctrl+Shift+G rozgrupowuje'); await key('Control+z'); ok((await get())[4].Cluster > 0, 'cofnięcie przywraca grupę');
  await click(1400, 650); await p.mouse.dblclick(...at(500, 330)); await p.keyboard.type('Pompa'); await key('Escape'); t = await get(); ok(t[1].Note === 'Pompa', 'dwuklik w grupie – napis na bloku'); await click(1400, 650);

  for (const h of [900, 720]) { await p.setViewportSize({ width: 1366, height: h }); await p.waitForTimeout(100); ok(await p.evaluate(() => { const r = document.getElementById('rail'); return r.scrollHeight <= r.clientHeight + 1; }), 'cały boczny pasek widoczny przy ' + h + ' px'); }
  await p.setViewportSize({ width: 1600, height: 900 });
  // przykładowy schemat do obejrzenia i do porównania z programem (Renderer.cs)
  await page([R(80, 280, 170, 90, { Id: 1, Note: 'Czujnik', Color: '#1F6FEB' }), R(620, 280, 170, 90, { Id: 2, Note: 'Sterownik', Color: '#1F6FEB', Fill: 1 }), R(1180, 280, 170, 90, { Id: 3, Note: 'Zawór', Color: '#1F6FEB' }), R(280, 520, 170, 90, { Id: 4, Note: 'Rejestrator', Color: GREEN }), { ...R(860, 60, 170, 90, { Id: 5, Note: 'Alarm' }), Kind: 7 }, R(860, 520, 170, 90, { Id: 6, Note: 'Zasilanie', Color: '#1B1B1B' }),
    { Kind: 12, Id: 10, GlueA: 1, PortA: 1, GlueB: 2, PortB: 3, A: {}, B: {}, Note: '4–20 mA', Color: '#1F6FEB' }, { Kind: 12, Id: 11, GlueA: 2, PortA: 1, GlueB: 3, PortB: 3, A: {}, B: {}, Color: '#1F6FEB' },
    { Kind: 12, Route: 1, GlueA: 10, AtA: 311000, GlueB: 4, PortB: 0, A: {}, B: {}, Color: GREEN }, { Kind: 12, Width: 5, GlueA: 6, PortA: 0, GlueB: 5, PortB: 2, A: {}, B: {}, Color: '#1B1B1B' }, { Kind: 12, Route: 1, GlueA: 6, PortA: 1, GlueB: 11, AtB: 750000, A: {}, B: {}, Color: RED }]);
  await p.locator('#cv').screenshot({ path: path.join(__dirname, 'wynik-schemat.png') });
  if (process.env.SCHEMAT) { fs.writeFileSync(process.env.SCHEMAT + '.json', JSON.stringify(await get())); fs.writeFileSync(process.env.SCHEMAT + '.png', Buffer.from((await p.evaluate(() => { select(-1); render(); return cv.toDataURL(); })).split(',')[1], 'base64')); }
  ok(errs.length === 0, 'brak błędów JS ' + errs.join(' | '));
  await b.close();
})();
