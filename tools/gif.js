// Instruktaż (docs/demo.gif): prawdziwy edytor w Playwright, program (C#) udawany jak w tests/web.
// node tools/gif.js [wynik.gif] [folder wariantu]   – kolory i tytuł z Brand.cs w tym folderze; domyślnie nuc
// Potrzebne: Playwright i ffmpeg.
const { chromium } = require('playwright'); const { execFileSync } = require('child_process');
const fs = require('fs'), os = require('os'), path = require('path');

const root = path.resolve(__dirname, '..'), out = path.resolve(process.argv[2] || path.join(root, 'docs/demo.gif'));
const own = !process.argv[3], cs = fs.readFileSync(own ? path.join(root, 'src/NucSnip/Brand.cs') : path.join(process.argv[3], 'Brand.cs'), 'utf8');
const color = name => new RegExp('\\b' + name + ' = H\\("(#[0-9a-fA-F]{6})"\\)').exec(cs)[1];
const brand = { title: /Title = "([^"]+)"/.exec(cs)[1], side: color('SideBg'), ...Object.fromEntries(
  ['BarBg', 'BarHover', 'CanvasBg', 'Border', 'Text', 'Muted', 'Accent', 'AccentHover', 'AccentText'].map(n => [n[0].toLowerCase() + n.slice(1), color(n)])) };
const W = 1200, H = 750, AW = 860, AH = 500;   // okno edytora i opisywana aplikacja

/** Zmyślona aplikacja, którą opisujemy. */
const APP = `<style>*{box-sizing:border-box}body{margin:0;font:15px Inter,"Segoe UI",sans-serif;color:#1b2430;background:#eef0f3}
header{height:52px;background:#1f2a3a;color:#fff;display:flex;align-items:center;justify-content:space-between;padding:0 22px;font-weight:600}header span{font-weight:400;opacity:.8}
nav{position:absolute;top:80px;left:28px;display:grid;gap:26px;color:#5a6472}nav b{color:#1b2430}
main{position:absolute;left:190px;top:74px;width:640px;height:404px;background:#fff;border-radius:12px;box-shadow:0 1px 4px #0002;padding:22px 26px}
h1{font-size:22px;margin:0 0 14px}label{display:block;font-size:13px;color:#5a6472;margin:0 0 5px}.f{border:1px solid #d3d8de;border-radius:7px;height:38px;padding:9px 12px;margin-bottom:13px}
.two{display:grid;grid-template-columns:1fr 1fr;gap:16px}#mail,#tel{font-weight:700;font-size:16px}.bad{color:#d92d20}button{font:600 14px Inter,sans-serif;border:0;border-radius:7px;padding:11px 22px;background:#a9b0ba;color:#fff;margin-right:8px}</style>
<header>Moja aplikacja<span>Pomoc · Konto</span></header><nav><b>Faktury</b><i style="font-style:normal">Klienci</i><i style="font-style:normal">Ustawienia</i></nav>
<main><h1>Nowa faktura</h1><label>Klient</label><div class="f">Firma Przykład sp. z o.o.</div>
<div class="two"><div><label>E-mail</label><div class="f"><span id="mail">anna@przyklad.pl</span></div></div><div><label>Telefon</label><div class="f"><span id="tel">600 000 000</span></div></div></div>
<label>Kwota</label><div class="f bad" id="sum">12 300,50 zł – zły format</div><label>Termin</label><div class="f">2027-01-15</div><button id="save">Zapisz</button></main>`;

const NOTES = ['Kwota z groszami jest odrzucana', 'Zapisz jest szary mimo poprawnych danych'];
const LINES = ['1. (ramka, środek) [do poprawy] ' + NOTES[0], '2. (strzałka, lewy dół) [do poprawy] ' + NOTES[1]];
const HEAD = ' · projekt: moja-aplikacja · okno: „Nowa faktura” · do poprawy\n';
const OCR = 'Moja aplikacja | Pomoc · Konto\nFaktury | Nowa faktura\nKlienci | Klient\nUstawienia | Firma Przykład sp. z o.o.\nE-mail | Telefon\n[ukryte] | [ukryte]\nKwota\n[1] 12 300,50 zł – zły format\nTermin\n2027-01-15\n[2] Zapisz';
const CHAT = '[zrzut]' + HEAD + LINES.join('\n');
const ONLY_TEXT = '[tekst ze zrzutu, bez obrazu]' + HEAD + LINES.join('\n') + '\ntekst ([1] = miejsce uwagi 1):\n' + OCR;
const tokens = text => Math.ceil(text.length / 3), IMG = Math.ceil(AW * AH / 750);   // jak AgentSize w C#

(async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'gif-')), b = await chromium.launch();
  const app = await b.newPage({ viewport: { width: AW, height: AH } }); await app.setContent(APP);
  const shot = 'data:image/png;base64,' + (await app.screenshot()).toString('base64');
  const where = {}; for (const id of ['mail', 'tel', 'sum', 'save']) where[id] = await app.locator('#' + id).boundingBox();
  await app.close();

  const p = await b.newPage({ viewport: { width: W, height: H } }); p.on('pageerror', e => { console.error(e.message); process.exitCode = 1; });
  await p.addInitScript(() => {
    const ls = []; window.__sent = [];
    window.chrome = { webview: { postMessage: m => window.__sent.push(JSON.parse(JSON.stringify(m))), addEventListener: (t, f) => ls.push(f) } };
    window.__dispatch = d => ls.forEach(f => f({ data: d }));
  });
  await p.goto('file://' + path.join(root, 'src/NucSnip/web/editor.html'));
  await p.addStyleTag({ content: `* { transition: none !important; animation: none !important; caret-color: transparent !important; }
    #gCap { position: fixed; left: 108px; top: 66px; z-index: 99; background: #111214; color: #fff; border: 1px solid #ffffff2e; border-radius: 9px; padding: 9px 15px; font: 600 18px/1.3 Inter, sans-serif; pointer-events: none; }
    #gCap small { display: block; font: 400 13.5px/1.35 Inter, sans-serif; color: #b9bec7; }
    #gCur { position: fixed; z-index: 100; width: 24px; pointer-events: none; }
    #gFull { position: fixed; inset: 0; z-index: 90; display: none; place-items: center; background: #17181b; }
    #gFull.show { display: grid; }
    #gFull .sel { margin-top: 60px; position: relative; outline: 3px solid ${brand.accent}; } #gFull .sel img { display: block; }
    #gFull .chat { width: 760px; background: #25272c; color: #eceef1; border-radius: 16px; padding: 20px; font: 15px/1.55 Inter, sans-serif; margin-top: 70px; }
    #gFull .chat img { width: 480px; display: block; border-radius: 8px; margin-bottom: 14px; } #gFull .chat p { margin: 0; white-space: pre-wrap; }` });
  await p.evaluate(() => document.body.insertAdjacentHTML('beforeend', '<div id="gFull"></div><div id="gCap"></div>' +
    '<svg id="gCur" viewBox="0 0 24 24"><path d="M4 2l16 9.5-7 1.6L9.5 20z" fill="#fff" stroke="#111" stroke-width="1.6" stroke-linejoin="round"/></svg>'));

  // ---------- klatki: zrzut strony + czas wyświetlania ----------
  const frames = []; let pos = [600, 400];
  const hold = async ms => { const f = path.join(dir, frames.length + '.png'); await p.screenshot({ path: f }); frames.push([f, ms]); };
  const cap = (pl, en) => p.evaluate(([pl, en]) => { for (const id of ['toast', 'zoom']) document.getElementById(id).classList.remove('show'); const c = document.getElementById('gCap'); c.textContent = pl; const s = document.createElement('small'); s.textContent = en; c.appendChild(s); }, [pl, en]);
  const full = html => p.evaluate(html => { const f = document.getElementById('gFull'); f.innerHTML = html; f.classList.toggle('show', !!html); }, html);
  const place = async q => { pos = q; await p.mouse.move(...q); await p.evaluate(([x, y]) => { const s = document.getElementById('gCur').style; s.left = x - 4 + 'px'; s.top = y - 2 + 'px'; }, q); };
  const move = async (q, n = 5) => { const a = pos; for (let i = 1; i <= n; i++) { const t = i / n, e = t * t * (3 - 2 * t); await place([a[0] + (q[0] - a[0]) * e, a[1] + (q[1] - a[1]) * e]); await hold(70); } };
  const host = m => p.evaluate(m => __dispatch(m), m);
  const at = async (x, y) => { const r = await p.locator('#cv').boundingBox(), s = await p.evaluate(() => [S.w, S.h]); return [r.x + x * r.width / s[0], r.y + y * r.height / s[1]]; };
  const drag = async (a, c) => { await move(await at(...a)); await p.mouse.down(); await move(await at(...c), 7); await p.mouse.up(); await hold(200); };
  const type = async text => { for (let i = 0; i < text.length; i += 4) { await p.keyboard.type(text.slice(i, i + 4)); await hold(80); } };
  const click = async (sel, wait) => { const r = await p.locator(sel).boundingBox(); await move([r.x + r.width / 2, r.y + r.height / 2]); await p.mouse.click(...pos); await p.waitForTimeout(60); await hold(wait); };
  const last = t => p.evaluate(t => __sent.filter(m => m.t === t).pop(), t);
  const total = text => host({ t: 'tokens', img: IMG, txt: tokens(text), total: IMG + tokens(text) });
  const open = async (url, w, h, blank) => { await host({ t: 'init', brand,
    palette: [['#E5262B', 'czerwony', 'do poprawy', 'R'], ['#F28C1A', 'pomarańczowy', 'do sprawdzenia', 'O'], ['#1A9E4B', 'zielony', 'OK', 'G'], ['#1F6FEB', 'niebieski', null, 'B'], ['#1B1B1B', 'czarny', null, 'K']]
      .map(([hex, name, status, key]) => ({ hex, name, status, key })),
    kinds: ['do poprawy', 'błąd', 'pytanie', 'informacja'], kind: 0, projects: ['moja-aplikacja'], project: 'moja-aplikacja', title: '', blank,
    settings: { snap: true, hops: true, colorStatus: true, compare: false, labels: true, agentSmall: true, light: false, lastColor: blank ? '#1F6FEB' : '#E5262B' },
    image: { url, unit: 1, agent: { w, h }, annotations: [] }, browse: null }); await p.waitForTimeout(250); await p.locator('#stage').focus(); };

  // 1. zrzut
  await open(shot, AW, AH, false); await total('[zrzut]' + HEAD);
  await full(`<div class="sel"><img src="${shot}"></div>`); await cap('1. Win+Shift+S – kliknij okno', 'Press Win+Shift+S and click a window'); await place([1000, 690]); await hold(900); await move([620, 420]); await hold(700);
  await full('');

  // 2. ramka i strzałka z uwagami
  await cap('2. Zaznacz i dopisz uwagę', 'Mark the spot, add a note'); await hold(900);
  const { sum, save, mail, tel } = where;
  await drag([sum.x - 7, sum.y - 7], [sum.x + sum.width * .5, sum.y + sum.height + 7]); await type(NOTES[0]); await hold(400); await p.keyboard.press('Enter');
  await p.keyboard.press('a'); await drag([save.x + save.width + 4, save.y + 18], [save.x + 260, save.y + 6]); await type(NOTES[1]); await hold(400); await p.keyboard.press('Enter');
  await total(CHAT); await hold(500);

  // 3. zamazywanie danych
  await cap('3. Zamaż e-maile i telefony – jeden klik', 'Blur e-mails and phone numbers in one click'); await hold(500);
  await click('#rail [data-redact]', 60);
  const rect = r => [r.x - 4, r.y - 3, r.width + 8, r.height + 6].map(Math.round);
  await host({ t: 'redact', id: (await last('redact')).id, error: null, mails: 1, phones: 1, rects: [rect(mail), rect(tel)] }); await p.waitForTimeout(60); await hold(1900);

  // 4. tylko tekst
  await cap('4. Tylko tekst zamiast obrazu – mniej tokenów', 'Send recognised text instead of the image – fewer tokens');
  await click('#textOnly', 60); await host({ t: 'ocr', text: OCR, error: null }); await host({ t: 'tokens', img: 0, txt: tokens(ONLY_TEXT), total: tokens(ONLY_TEXT) }); await p.waitForTimeout(60); await hold(2400);
  await click('#textOnly', 60); await total(CHAT); await p.waitForTimeout(60); await hold(400);

  // 5. wklejenie
  const marked = await p.evaluate(() => { select(-1); render(); return cv.toDataURL(); });
  await cap('5. Enter, a potem Ctrl+V w czacie AI', 'Enter, then Ctrl+V in any AI chat'); await hold(800);
  await full(`<div class="chat"><img src="${marked}"><p></p></div>`); await p.evaluate(t => { document.querySelector('#gFull p').textContent = t; }, CHAT); await place([1130, 700]); await hold(3200);

  // 6. czysta kartka
  const white = await p.evaluate(() => { const c = document.createElement('canvas'); c.width = 860; c.height = 500; const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, 860, 500); return c.toDataURL(); });
  await host({ t: 'clear' }); await open(white, AW, AH, true); await total('[zrzut] · projekt: moja-aplikacja · do poprawy'); await p.waitForTimeout(60); await full('');
  await cap('6. Ctrl+N – czysta kartka na schemat', 'Ctrl+N – blank page for a diagram'); await hold(800);
  const block = async (a, c, name) => { await p.keyboard.press('2'); await drag(a, c); await p.keyboard.press('F2'); await type(name); await p.keyboard.press('Enter'); await p.locator('#stage').focus(); await hold(150); };
  await block([60, 110], [250, 190], 'Zamówienie'); await block([600, 116], [790, 196], 'Faktura'); await block([330, 350], [520, 430], 'Magazyn');
  await cap('6. Łączniki trzymają się bloków, kropka = połączenie', 'Connectors stick to blocks, a dot joins lines');
  await click('#rail [data-route="1"]', 150); await drag([250, 150], [600, 156]); await drag([425, 153], [425, 350]); await hold(700);
  // przesunięty blok: łącznik i odgałęzienie idą za nim, linie pomocnicze pilnują wysokości
  await p.keyboard.press('v'); await p.mouse.click(...await at(80, 460)); await drag([695, 135], [695, 129]); await drag([425, 420], [560, 440]); await hold(1100);

  // 7. motyw
  await p.evaluate(() => { select(-1); setMove(); render(); }); await cap('7. Jasny albo ciemny motyw', 'Light or dark theme'); await click('#theme', 1800);
  await p.evaluate(() => { document.getElementById('gCur').style.display = 'none'; }); await cap(brand.title, 'Windows 10/11 · jeden plik / one file' + (own ? ' · GPL-3.0' : ''));
  await hold(1800); await b.close();

  const list = path.join(dir, 'lista.txt'), end = frames[frames.length - 1][0];
  fs.writeFileSync(list, frames.map(([f, ms]) => `file '${f}'\nduration ${ms / 1000}`).join('\n') + `\nfile '${end}'\n`);
  execFileSync('ffmpeg', ['-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', list, '-vsync', 'vfr', '-filter_complex',
    '[0:v]split[a][b];[a]palettegen=max_colors=160:stats_mode=full[p];[b][p]paletteuse=dither=none:diff_mode=rectangle', '-loop', '0', out]);
  fs.rmSync(dir, { recursive: true });
  console.log(out, frames.length + ' klatek', Math.round(frames.reduce((s, f) => s + f[1], 0) / 1000) + ' s', Math.round(fs.statSync(out).size / 1024) + ' KB');
})();
