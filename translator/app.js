// The page of the translator window. Kraplia (C#) only downloads files and handles the clipboard;
// the text is translated right here, in a background thread, and never leaves the computer.
'use strict';
const $ = id => document.getElementById(id);
const host = m => { try { chrome.webview.postMessage(m); } catch (e) { } };
const src = $('src'), dst = $('dst'), from = $('from'), to = $('to'), dlg = $('dlg');
let T = {}, langs = [], sizes = {}, installed = new Set(), busy = {}, detected = 'en', names, turn = 0, timer, rest, pinned = false;

// ---------- files saved by Kraplia: each one is a script that calls KT.put(name, {part: base64 of gzip}) ----------
const waiting = {};
const KT = { put(name, parts) { if (waiting[name]) waiting[name].ok(parts); delete waiting[name]; } };

function read(name) {
  return new Promise((ok, no) => {
    const s = document.createElement('script');
    waiting[name] = { ok };
    s.onload = () => s.remove();
    s.onerror = () => { s.remove(); delete waiting[name]; no(new Error('no file ' + name)); };
    s.src = '../models/' + name + '.js?' + Date.now();
    document.head.append(s);
  });
}

async function unpack(b64) {
  let u;
  if (Uint8Array.fromBase64) u = Uint8Array.fromBase64(b64);
  else { const b = atob(b64); u = new Uint8Array(b.length); for (let i = 0; i < b.length; i++) u[i] = b.charCodeAt(i); }
  return new Response(new Blob([u]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer();
}

// ---------- engine ----------
let worker = null, calls = new Map(), n = 0, ready = null;

function call(d, move) {
  return new Promise((ok, no) => { d.id = ++n; calls.set(d.id, { ok, no }); worker.postMessage(d, move || []); });
}

function stop() {
  if (worker) worker.terminate();
  calls.forEach(c => c.no(new Error('Aborted')));
  calls.clear(); worker = ready = null;
}

function start() {
  return ready || (ready = (async () => {
    const e = await read('engine');
    const glue = new TextDecoder().decode(await unpack(e.glue)), wasm = await unpack(e.wasm);
    worker = new Worker(URL.createObjectURL(new Blob([$('w').textContent], { type: 'text/javascript' })));
    worker.onmessage = ev => {
      const c = calls.get(ev.data.id); calls.delete(ev.data.id);
      if (c) ev.data.error ? c.no(new Error(ev.data.error)) : c.ok(ev.data.result);
    };
    worker.onerror = ev => { console.log('worker', ev.message); stop(); };
    await call({ op: 'init', glue, wasm }, [wasm]);
  })().catch(e => { ready = null; throw e; }));
}

const chainOf = (a, b) => a === b ? [] : a === 'en' || b === 'en' ? [a + '-' + b] : [a + '-en', 'en-' + b];

async function prepare(chain) {
  await start();
  for (const p of await call({ op: 'need', chain })) {
    $('stat').textContent = T.loading;
    const raw = await read(p), files = {};
    for (const k in raw) files[k] = await unpack(raw[k]);
    await call({ op: 'load', pair: p, files }, Object.values(files));
  }
}

// ---------- text ----------
const WORDS = {
  en: 'the and is are you to of in that it for this with what how not we have hello',
  fr: 'le la les et est une des que pour dans vous je pas ce qui avec bonjour nous sur du',
  de: 'der die das und ist nicht ich sie ein eine zu mit wir auf für es wie den hallo',
  pl: 'i w nie na się to jest że z do jak co ale czy cześć jestem mam o dla po',
  pt: 'o a os e é que de não um uma para com você eu do da em por olá como está'
};

function detect(t) {
  const c = r => (t.match(r) || []).length;
  if (c(/[\u3040-\u30ff]/g)) return 'ja';
  if (c(/[\uac00-\ud7af]/g)) return 'ko';
  const latin = c(/[a-zà-žß]/gi), cyr = c(/[а-яёіїєґ]/gi), arab = c(/[\u0600-\u06ff]/g), han = c(/[\u4e00-\u9fff]/g);
  const top = Math.max(latin, cyr, arab, han * 2);
  if (!top) return null;
  if (top === han * 2) return 'zh';
  if (top === arab) return 'ar';
  const words = t.toLowerCase().match(/[\p{L}'’]+/gu) || [];
  if (top === cyr) {
    const s = c(/[ыэъё]/gi) * 2 + words.filter(w => /^(и|что|как|это|привет|нет|есть|мне|или|если|спасибо|где|когда)$/.test(w)).length * 2;
    const u = c(/[іїєґ]/gi) * 2 + words.filter(w => /^(й|та|що|як|це|привіт|ні|є|або|якщо|дякую|де|коли|мене|буде|добре)$/.test(w)).length * 2;
    return s > u ? 'ru' : 'uk';
  }
  const marks = { fr: /[àâçèêëîïôœùû]/gi, de: /[äöüß]/gi, pl: /[ąćęłńśźż]/gi, pt: /[ãõ]/gi };
  let best = 'en', score = 0;
  for (const l in WORDS) {
    const set = WORDS[l].split(' ');
    const v = words.filter(w => set.includes(w)).length * 2 + (marks[l] ? c(marks[l]) * 1.5 : 0);
    if (v > score) { best = l; score = v; }
  }
  return best;
}

// The engine does not split Chinese and Japanese into sentences by itself.
function sentences(line, l) {
  if (l !== 'zh' && l !== 'ja') return [line];
  return Array.from(new Intl.Segmenter(l, { granularity: 'sentence' }).segment(line), s => s.segment).filter(s => s.trim());
}

const TWICE = /(^|[.!?。！？]\s*)([^.!?。！？]{1,40}[.!?。！？])\s*\2(?=\s|$|[^.!?])/u;

function polish(out, line, l) {
  out = out.trim();
  if (!TWICE.test(line)) out = out.replace(TWICE, '$1$2');        // "Hallo! Hallo!" from a single "Hello!"
  if (l === 'zh' || l === 'ja') {
    const wide = { ',': l === 'ja' ? '、' : '，', '!': '！', '?': '？', ';': '；', ':': '：', '.': '。' };
    out = out.replace(/([\u3040-\u30ff\u4e00-\u9fff])([,!?;:.])\s*(?!\w)/g, (_, a, b) => a + wide[b]);
  }
  return out;
}

const pair = () => { const a = from.value === 'auto' ? detected : from.value; return [a, to.value]; };
const missing = () => [...new Set(pair())].filter(l => l !== 'en' && !installed.has(l)).concat(installed.has('en') ? [] : ['en']);

function later(ms) { clearTimeout(timer); timer = setTimeout(run, ms); }

async function run(again) {
  const my = ++turn, text = src.value;
  host('text|' + text);
  if (from.value === 'auto') { const d = detect(text); if (d && d !== detected) detected = d; }
  let [a, b] = pair();
  labels();
  if (showNote() || !text.trim()) { dst.value = ''; $('stat').textContent = text.trim() ? '' : T.offline; return; }
  try {
    const chain = chainOf(a, b);
    if (chain.length) await prepare(chain);
    if (my !== turn) return;
    clearTimeout(rest); rest = setTimeout(stop, 180000);      // nobody translates: give the memory back
    $('stat').textContent = T.working;
    const lines = text.split(/\r?\n/), out = [];
    for (const line of lines) {
      if (!chain.length || !/\p{L}/u.test(line)) out.push(line);
      else {
        const lead = line.match(/^\s*/)[0], bits = sentences(line.trim(), a);
        const r = await call({ op: 'tr', chain, texts: bits });
        if (my !== turn) return;
        out.push(lead + polish(r.map(x => x.trim()).join(b === 'zh' || b === 'ja' ? '' : ' '), line, b));
      }
      dst.value = out.join('\n');
    }
    $('stat').textContent = T.offline;
  } catch (e) {
    console.log(e);
    if (my !== turn) return;
    stop();                                   // the engine cannot go on after an error: start a fresh one
    if (again !== true) return run(true);
    $('stat').textContent = T.failed;
    host('log|' + e.message);
  }
}

// ---------- controls ----------
const name = l => { const s = names.of(l) || l; return s[0].toUpperCase() + s.slice(1); };
const mb = l => Math.round(sizes[l] / 1e6) + ' ' + T.mb;

function fill() {
  const f = from.value || T.from, t = to.value || T.to;
  from.replaceChildren(new Option(T.auto, 'auto'), ...langs.map(l => new Option(name(l), l)));
  to.replaceChildren(...langs.map(l => new Option(name(l), l)));
  from.value = f; to.value = t;
  if (!from.value) from.value = 'auto';
  if (!to.value) to.value = 'en';
  labels();
}

function labels() {
  from.options[0].text = T.auto + (src.value.trim() ? ' · ' + name(detected) : '');
  $('info').textContent = src.value.length ? src.value.length.toLocaleString() : '';
}

function showNote() {
  const need = src.value.trim() || !installed.has('en') ? missing() : [];
  $('note').classList.toggle('show', need.length > 0);
  if (!need.length) return false;
  const b = $('note').lastElementChild, going = need.find(l => busy[l] !== undefined);
  $('note').firstElementChild.textContent = going !== undefined ? T.getting.replace('{0}', name(going)) + ' ' + busy[going] + '%'
    : T.need.replace('{0}', need.map(name).join(', '));
  b.textContent = going !== undefined ? T.cancel : T.get + ' · ' + Math.round(need.reduce((s, l) => s + sizes[l], 0) / 1e6) + ' ' + T.mb;
  b.onclick = () => { if (going !== undefined) host('cancel|'); else need.forEach(l => host('get|' + l)); };
  return true;
}

function list() {
  $('list').replaceChildren(...langs.map(l => {
    const r = document.createElement('div'), b = document.createElement('b'), s = document.createElement('small'), k = document.createElement('button');
    r.className = 'row'; b.textContent = name(l);
    const on = installed.has(l), going = busy[l] !== undefined;
    s.textContent = going ? busy[l] + '%' : on ? T.ready : mb(l);
    k.textContent = going ? T.cancel : on ? T.del : T.get;
    if (!on && !going) k.className = 'p';
    k.hidden = l === 'en' && on;               // English is the bridge between all other languages
    k.onclick = () => host(going ? 'cancel|' : (on ? 'del|' : 'get|') + l);
    r.append(b, s, k); return r;
  }));
}

function save() { host('save|' + from.value + ',' + to.value); }

src.oninput = () => later(300);
from.onchange = to.onchange = () => { save(); later(0); };
$('swap').onclick = () => {
  const [a, b] = pair(), t = dst.value;
  from.value = b; to.value = a;
  if (t) src.value = t;
  save(); later(0); src.focus();
};
$('clear').onclick = () => { src.value = ''; later(0); src.focus(); };
$('paste').onclick = () => { host('paste|'); src.focus(); };
$('copy').onclick = () => { if (dst.value) { host('copy|' + dst.value); $('stat').textContent = T.copied; } };
$('pin').onclick = () => { pinned = !pinned; $('pin').classList.toggle('on', pinned); $('pin').setAttribute('aria-pressed', pinned); host('pin|' + (pinned ? 1 : 0)); };
$('move').onclick = () => { host('text|' + src.value); host('move|'); };
$('langs').onclick = () => { list(); dlg.showModal(); };
$('x').onclick = () => dlg.close();
document.onkeydown = e => {
  if (e.key === 'Escape' && !dlg.open) host('close|');
  if (e.ctrlKey && e.key === 'Enter') { e.preventDefault(); $('copy').click(); }
};
document.oncontextmenu = e => { if (e.target.tagName !== 'TEXTAREA') e.preventDefault(); };

const on = {
  init(d) {
    T = d.text; langs = d.langs; sizes = d.sizes; installed = new Set(d.installed);
    T.from = d.from; T.to = d.to;
    names = new Intl.DisplayNames([d.ui], { type: 'language' });
    document.documentElement.lang = d.ui;
    for (const k in d.colors) document.documentElement.style.setProperty('--' + k, d.colors[k]);
    document.documentElement.style.colorScheme = d.light ? 'light' : 'dark';
    src.placeholder = T.hint; dst.placeholder = T.title;
    for (const [id, s] of Object.entries({ move: T.move, swap: T.swap, langs: T.langs, pin: T.pin, paste: T.paste, clear: T.clear, copy: T.copy, x: T.close })) { $(id).title = s; $(id).setAttribute('aria-label', s); }
    from.setAttribute('aria-label', T.fromLabel); to.setAttribute('aria-label', T.toLabel);
    pinned = d.pinned; $('pin').classList.toggle('on', pinned);
    dlg.querySelector('h2').textContent = T.langs;
    document.body.classList.toggle('docked', d.docked);
    $('move').textContent = d.docked ? '\uE8A7' : '\uE73F';
    if (!src.value) src.value = d.value;
    from.value = to.value = '';
    fill(); later(0); src.focus();
  },
  state(d) { installed = new Set(d.installed); busy = d.busy; if (dlg.open) list(); if (d.changed) later(0); else showNote(); },
  error(d) { $('stat').textContent = d.message; },
  paste(d) { src.setRangeText(d.value, src.selectionStart, src.selectionEnd, 'end'); later(0); }
};
if (window.chrome && chrome.webview) { chrome.webview.addEventListener('message', e => on[e.data.type](e.data)); host('ready|'); }
