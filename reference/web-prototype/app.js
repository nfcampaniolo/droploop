'use strict';
const { HUM, AI, NEU } = Engine;
const $ = (id) => document.getElementById(id);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const CANCEL = { cancel: true };

// ======================================================================= salvataggi
const KEY = 'catena4_v2';
let store = { best: 0, bestLevel: 0, reserve: 0, puz: {}, ris: [], risDone: 0, seeded: false };
function loadStore() { try { const j = localStorage.getItem(KEY); if (j) Object.assign(store, JSON.parse(j)); } catch (e) {} }
function saveStore() { try { localStorage.setItem(KEY, JSON.stringify(store)); } catch (e) {} }

// ======================================================================= solutore (worker o thread principale)
const WORKER_CODE = `
let solver=null;
onmessage=async(e)=>{const m=e.data;const out={id:m.id};
try{
 if(m.op==='init'){const bin=atob(m.b64);const bytes=new Uint8Array(bin.length);for(let i=0;i<bin.length;i++)bytes[i]=bin.charCodeAt(i);const r=await WebAssembly.instantiate(bytes,{});solver=Engine.makeSolver(r.instance.exports);}
 else if(m.op==='reset')solver.reset();
 else if(m.op==='scores')out.v=Engine.plainScores(solver,m.state,m.mover);
 else if(m.op==='flipScores')out.v=Engine.scoresWithFlip(solver,m.state,m.mover);
 else if(m.op==='grav')out.v=Engine.valueGrav(solver,m.state,m.col,m.mover);
 else if(m.op==='intr')out.v=Engine.valueIntruder(solver,m.state,m.col,m.mover);
}catch(err){out.err=String(err&&err.message||err);}
postMessage(out);};`;

const Solver = (function () {
  let worker = null, direct = null, nid = 1;
  const pend = new Map();
  function bytes() { const bin = atob(WASM_B64); const b = new Uint8Array(bin.length); for (let i = 0; i < bin.length; i++) b[i] = bin.charCodeAt(i); return b; }
  function call(msg) { return new Promise((res, rej) => { const id = nid++; pend.set(id, { res, rej }); worker.postMessage(Object.assign({ id }, msg)); }); }
  async function init() {
    try {
      const src = document.getElementById('engine-src').textContent + '\n' + WORKER_CODE;
      const url = URL.createObjectURL(new Blob([src], { type: 'text/javascript' }));
      worker = new Worker(url);
      worker.onmessage = (e) => { const p = pend.get(e.data.id); if (p) { pend.delete(e.data.id); e.data.err ? p.rej(new Error(e.data.err)) : p.res(e.data.v); } };
      worker.onerror = () => { for (const p of pend.values()) p.rej(new Error('worker')); pend.clear(); };
      await Promise.race([call({ op: 'init', b64: WASM_B64 }), new Promise((_, rej) => setTimeout(() => rej(new Error('timeout worker')), 5000))]);
    } catch (err) {
      worker = null;
      const r = await WebAssembly.instantiate(bytes(), {});
      direct = Engine.makeSolver(r.instance.exports);
    }
  }
  const ready = init();
  function run(op, a) {
    return ready.then(() => {
      if (worker) return call(Object.assign({ op }, a));
      return new Promise((res) => setTimeout(() => {
        let v;
        if (op === 'scores') v = Engine.plainScores(direct, a.state, a.mover);
        else if (op === 'flipScores') v = Engine.scoresWithFlip(direct, a.state, a.mover);
        else if (op === 'grav') v = Engine.valueGrav(direct, a.state, a.col, a.mover);
        else if (op === 'intr') v = Engine.valueIntruder(direct, a.state, a.col, a.mover);
        else if (op === 'reset') direct.reset();
        res(v);
      }, 0));
    });
  }
  return {
    ready: () => ready,
    mode: () => (worker ? 'worker' : 'diretto'),
    scores: (state, mover) => run('scores', { state, mover }),
    flipScores: (state, mover) => run('flipScores', { state, mover }),
    grav: (state, col, mover) => run('grav', { state, col, mover }),
    intr: (state, col, mover) => run('intr', { state, col, mover }),
    reset: () => run('reset', {}),
  };
})();

// ======================================================================= scacchiera (vista)
const Board = (function () {
  const el = $('board'), layer = $('discs'), colsEl = $('cols'), face = $('face');
  let els = [[], [], [], [], [], [], []];
  let g = 0;
  // faccia con i buchi
  (function buildFace() {
    let d = 'M18 0H682A18 18 0 0 1 700 18V582A18 18 0 0 1 682 600H18A18 18 0 0 1 0 582V18A18 18 0 0 1 18 0Z';
    let rings = '';
    for (let c = 0; c < 7; c++) for (let r = 0; r < 6; r++) {
      const cx = c * 100 + 50, cy = r * 100 + 50, R = 43;
      d += `M${cx + R} ${cy}A${R} ${R} 0 1 0 ${cx - R} ${cy}A${R} ${R} 0 1 0 ${cx + R} ${cy}Z`;
      rings += `<circle cx="${cx}" cy="${cy}" r="${R}" fill="none" stroke="rgba(0,0,0,.35)" stroke-width="3"/>`;
    }
    face.innerHTML = `<defs><linearGradient id="fg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2a4a9c"/><stop offset="1" stop-color="#1b3374"/></linearGradient></defs>
      <path d="${d}" fill="url(#fg)" fill-rule="evenodd"/>${rings}`;
    for (let c = 0; c < 7; c++) { const b = document.createElement('button'); b.dataset.c = c; b.setAttribute('aria-label', 'Colonna ' + (c + 1)); colsEl.appendChild(b); }
  })();
  const pos = (c, i, gg) => { const sr = gg === 0 ? i : 5 - i; return { left: (c * 100) / 7, top: ((5 - sr) * 100) / 6 }; };
  function mk(v) { const d = document.createElement('div'); d.className = 'disc ' + (v === HUM ? 'h' : v === AI ? 'a' : 'n'); d.appendChild(document.createElement('i')); return d; }
  function setState(s) {
    layer.innerHTML = ''; els = [[], [], [], [], [], [], []]; g = s.g; el.dataset.g = g;
    for (let c = 0; c < 7; c++) for (let i = 0; i < s.cols[c].length; i++) {
      const d = mk(s.cols[c][i]); const p = pos(c, i, g);
      d.style.left = p.left + '%'; d.style.top = p.top + '%';
      layer.appendChild(d); els[c].push(d);
    }
    clearMarks();
  }
  function clearMarks() { layer.querySelectorAll('.last,.win').forEach((x) => x.classList.remove('last', 'win')); for (const b of colsEl.children) b.classList.remove('hint'); }
  function drop(c, i, v, gg) {
    return new Promise((res) => {
      layer.querySelectorAll('.last').forEach((x) => x.classList.remove('last'));
      const d = mk(v); const p = pos(c, i, gg);
      d.style.left = p.left + '%'; d.style.transition = 'none';
      const startTop = gg === 0 ? -100 / 6 : 100;
      d.style.top = startTop + '%';
      layer.appendChild(d); els[c].push(d);
      void d.offsetWidth;
      const dist = Math.abs(p.top - startTop) / (100 / 6);
      const dur = 0.2 + 0.055 * dist;
      d.style.transition = `top ${dur}s cubic-bezier(.5,0,.85,.55)`;
      d.style.top = p.top + '%';
      d.classList.add('last');
      setTimeout(res, dur * 1000 + 40);
    });
  }
  function flip(s) {
    g = s.g; el.dataset.g = g;
    for (let c = 0; c < 7; c++) {
      els[c].reverse();
      for (let i = 0; i < els[c].length; i++) {
        const d = els[c][i]; const p = pos(c, i, g);
        d.style.transition = 'top .9s cubic-bezier(.6,0,.35,1)';
        d.style.left = p.left + '%'; d.style.top = p.top + '%';
      }
    }
    return sleep(980);
  }
  function mark(cells) { for (const [c, i] of cells) if (els[c][i]) els[c][i].classList.add('win'); }
  function hintCols(cols) { for (const c of cols) colsEl.children[c].classList.add('hint'); }
  function setEnabled(s, on) { for (let c = 0; c < 7; c++) colsEl.children[c].disabled = !on || s.cols[c].length >= 6; }
  return { setState, drop, flip, mark, hintCols, clearMarks, setEnabled, colsEl, get g() { return g; } };
})();

// ======================================================================= interfaccia di partita
const LABEL = {
  brillante: ['✦', 'Brillante', 100, 40],
  migliore: ['★', 'Migliore', 100, 20],
  buona: ['✓', 'Buona', 80, 10],
  imprecisione: ['?!', 'Imprecisione', 45, 0],
  svista: ['??', 'Svista', 0, -25],
};
const UI = { pending: null, armed: null, used: { grav: false, intr: false }, specialsOn: true, tick: null, clockOn: false, tleft: 0 };

function fmtClock(t) {
  t = Math.max(0, t);
  const m = Math.floor(t / 60), s = Math.floor(t % 60);
  if (t < 10) return `${s}.${Math.floor((t * 10) % 10)}`;
  return `${m}:${String(s).padStart(2, '0')}`;
}
function showClock() {
  const c = $('clock');
  if (!UI.clockOn) { c.textContent = '—'; c.className = 'clock off'; return; }
  c.textContent = fmtClock(UI.tleft);
  c.className = 'clock' + (UI.tleft < 10 ? ' low' : '');
}
function showLives(n) { $('gLives').textContent = n == null ? '' : '♥'.repeat(Math.max(0, n)); }
function setBanner(t) { $('banner').innerHTML = t || ''; }
function showBadge(cls, extra) {
  const b = $('badge');
  if (!cls) { b.innerHTML = ''; return; }
  const [ic, name] = LABEL[cls];
  b.innerHTML = `<span class="pill c-${cls}">${ic} ${name}</span>${extra ? `<small>${extra}</small>` : ''}`;
}
function addChip(cls) {
  const [ic] = LABEL[cls];
  const d = document.createElement('div'); d.className = 'chip c-' + cls; d.textContent = ic; d.title = LABEL[cls][1];
  $('chips').appendChild(d);
}
function refreshSpecials() {
  $('spRow').classList.toggle('hide', !UI.specialsOn);
  const g = $('spGrav'), i = $('spIntr');
  g.disabled = UI.used.grav || !UI.canArm; i.disabled = UI.used.intr || !UI.canArm;
  g.classList.toggle('armed', UI.armed === 'grav'); i.classList.toggle('armed', UI.armed === 'intr');
  $('spGravS').textContent = UI.used.grav ? 'Già usata' : UI.armed === 'grav' ? 'Armata: ora scegli la colonna' : 'Annuncia: dopo la risposta si ribalta';
  $('spIntrS').textContent = UI.used.intr ? 'Già usato' : UI.armed === 'intr' ? 'Armato: ora scegli la colonna' : 'Una pedina neutra cade a caso';
  if (UI.armed === 'grav') setBanner('Gravità armata: dopo la risposta avversaria ogni colonna si ribalta. Può creare linee per te <b>e per lui</b>.');
  else if (UI.armed === 'intr') setBanner('Intruso armato: dopo la tua mossa cade una pedina neutra in una colonna a caso.');
  else if (!UI.pendingFlip) setBanner(UI.note || '');
}
$('spGrav').onclick = () => { if (UI.used.grav) return; UI.armed = UI.armed === 'grav' ? null : 'grav'; refreshSpecials(); };
$('spIntr').onclick = () => { if (UI.used.intr) return; UI.armed = UI.armed === 'intr' ? null : 'intr'; refreshSpecials(); };
Board.colsEl.addEventListener('click', (e) => {
  const b = e.target.closest('button'); if (!b || b.disabled) return;
  if (UI.pending) { const p = UI.pending; UI.pending = null; p({ col: +b.dataset.c, special: UI.armed }); }
});
document.addEventListener('keydown', (e) => {
  if (e.key >= '1' && e.key <= '7' && UI.pending) { const p = UI.pending; UI.pending = null; p({ col: +e.key - 1, special: UI.armed }); }
});

function toast(t) { const el = $('toast'); el.textContent = t; el.style.display = 'block'; clearTimeout(toast.t); toast.t = setTimeout(() => (el.style.display = 'none'), 2200); }

// ---- panel helpers
function showIntro({ title, goal, list }) {
  return new Promise((res) => {
    $('iTitle').textContent = title; $('iGoal').innerHTML = goal;
    $('iList').innerHTML = list.map((x) => `<li>${x}</li>`).join('');
    $('intro').classList.add('on');
    $('iGo').onclick = () => { $('intro').classList.remove('on'); res(); };
  });
}
function showSheet(html, handlers, peek) {
  return new Promise((res) => {
    $('sheetBody').innerHTML = html + (peek ? '<button class="btn alt row" id="bPeek">Guarda la scacchiera</button>' : '');
    $('sheet').classList.add('on'); $('peekBtn').style.display = 'none';
    const pk = $('sheetBody').querySelector('#bPeek');
    if (pk) pk.onclick = () => { $('sheet').classList.remove('on'); $('peekBtn').style.display = 'block'; };
    $('peekBtn').onclick = () => { $('peekBtn').style.display = 'none'; $('sheet').classList.add('on'); };
    for (const [id, val] of Object.entries(handlers)) { const b = $('sheetBody').querySelector('#' + id); if (b) b.onclick = () => { $('sheet').classList.remove('on'); $('peekBtn').style.display = 'none'; res(val); }; }
  });
}

// ======================================================================= la partita
let matchToken = 0;
function checkCancel(my) { if (my !== matchToken) throw CANCEL; }

function humanInput(my) {
  return new Promise((resolve) => {
    UI.pending = resolve;
    if (UI.clockOn) {
      let last = performance.now();
      clearInterval(UI.tick);
      UI.tick = setInterval(() => {
        if (my !== matchToken) { clearInterval(UI.tick); return; }
        const now = performance.now(); UI.tleft -= (now - last) / 1000; last = now; showClock();
        if (UI.tleft <= 0) { clearInterval(UI.tick); UI.pending = null; UI.tleft = 0; showClock(); resolve({ timeout: true }); }
      }, 100);
    }
  });
}

async function rateMove(before, col, special, sc) {
  const best = Math.max(...sc.filter((v) => v !== null));
  if (!special) return Engine.classifyPlain(sc, col, before, HUM);
  if (special === 'grav') { const v = await Solver.grav(before, col, HUM); return { cls: Engine.classifySpecial('grav', best, v), best, chosen: v }; }
  const v = await Solver.intr(before, col, HUM);
  return { cls: Engine.classifySpecial('intr', best, v), best, chosen: v.mean };
}

// cfg: {state, label, blunder, clock:{total,inc}|null, specials, goal, failOnDrop, lives, score}
async function playMatch(cfg) {
  const my = ++matchToken;
  const st = Engine.clone(cfg.state);
  UI.st = st;
  Board.setState(st);
  $('chips').innerHTML = ''; showBadge(null); setBanner(''); $('thinking').textContent = '';
  UI.used = { grav: !cfg.specials, intr: !cfg.specials }; UI.armed = null; UI.specialsOn = cfg.specials; UI.pendingFlip = false; UI.canArm = false; UI.note = '';
  UI.clockOn = !!cfg.clock; UI.tleft = cfg.clock ? cfg.clock.total : 0;
  refreshSpecials(); showClock();
  const rec = { moves: [], result: null, newRis: 0, tleft: 0, fail: null, usedSpecial: [] };
  let pendFlip = false;
  let scP = Solver.scores(st, HUM);
  try {
    for (;;) {
      // ---- turno dell'umano
      $('thinking').textContent = 'Analizzo la posizione…';
      Board.setEnabled(st, false);
      const sc = await scP; checkCancel(my);
      $('thinking').textContent = '';
      Board.setEnabled(st, true); UI.canArm = cfg.specials; refreshSpecials();
      const choice = await humanInput(my); checkCancel(my);
      clearInterval(UI.tick);
      Board.setEnabled(st, false); UI.canArm = false;
      if (choice.timeout) { rec.result = 'timeout'; break; }
      if (UI.clockOn && cfg.clock.inc) { UI.tleft += cfg.clock.inc; showClock(); }
      const col = choice.col, special = choice.special;
      const before = Engine.clone(st);
      const row = Engine.drop(st, col, HUM);
      if (special) { UI.used[special] = true; rec.usedSpecial.push(special); }
      UI.armed = null; UI.note = ''; refreshSpecials(); setBanner('');
      await Board.drop(col, row, HUM, st.g); checkCancel(my);
      const winLine = Engine.winAt(st, col, row, HUM) ? Engine.lineCellsAt(st, col, row, HUM) : null;
      let boardFull = Engine.empties(st) === 0;

      // intruso: cade subito dopo la mossa
      if (special === 'intr' && !winLine) {
        const ks = Engine.legal(st);
        if (ks.length) {
          const k = ks[Math.floor(Math.random() * ks.length)];
          UI.note = `◆ Intruso in colonna ${k + 1}`; setBanner(UI.note);
          const r2 = Engine.drop(st, k, NEU);
          await Board.drop(k, r2, NEU, st.g); checkCancel(my);
          boardFull = Engine.empties(st) === 0;
        }
      }
      if (special === 'grav' && !winLine && !boardFull) { pendFlip = true; UI.pendingFlip = true; setBanner('↕ Gravità annunciata: si ribalta dopo la risposta avversaria'); }

      // risposta dell'avversario in calcolo mentre valutiamo la mossa
      let aiP = null;
      if (!winLine && !boardFull) aiP = pendFlip ? Solver.flipScores(st, AI) : Solver.scores(st, AI);
      $('thinking').textContent = special ? 'Valuto la mossa speciale…' : '';
      const rating = await rateMove(before, col, special, sc); checkCancel(my);
      $('thinking').textContent = '';
      rec.moves.push({ cls: rating.cls, col, special, best: rating.best, chosen: rating.chosen });
      showBadge(rating.cls); addChip(rating.cls);
      if (!special && (rating.cls === 'imprecisione' || rating.cls === 'svista')) {
        const g = Engine.gridString(before);
        if (!store.ris.some((r) => r.g === g && r.gg === before.g)) { store.ris.push({ g, gg: before.g, src: cfg.src || 'inf' }); if (store.ris.length > 60) store.ris.shift(); rec.newRis++; saveStore(); }
      }
      if (cfg.failOnDrop && (rating.cls === 'imprecisione' || rating.cls === 'svista')) {
        const goodCols = []; for (let c = 0; c < 7; c++) if (sc[c] !== null && Engine.sgn(sc[c]) === Engine.sgn(rating.best)) goodCols.push(c);
        rec.result = 'fail'; rec.fail = { goodCols, played: col }; Board.hintCols(goodCols); break;
      }
      if (winLine) { Board.mark(winLine); rec.result = 'win'; break; }
      if (boardFull) { rec.result = 'draw'; break; }

      // ---- turno dell'avversario
      $('thinking').textContent = 'L\'avversario pensa…';
      const t0 = performance.now();
      const scA = await aiP; checkCancel(my);
      const col2 = Engine.aiPick(scA, cfg.blunder || 0, Math.random);
      const wait = 650 - (performance.now() - t0); if (wait > 0) await sleep(wait);
      checkCancel(my);
      $('thinking').textContent = '';
      const row2 = Engine.drop(st, col2, AI);
      await Board.drop(col2, row2, AI, st.g); checkCancel(my);
      if (Engine.winAt(st, col2, row2, AI)) { Board.mark(Engine.lineCellsAt(st, col2, row2, AI)); rec.result = 'loss'; break; }
      if (Engine.empties(st) === 0) { rec.result = 'draw'; break; }
      if (pendFlip) {
        pendFlip = false; UI.pendingFlip = false;
        setBanner('↕ La gravità si inverte!');
        await sleep(350);
        Engine.flip(st);
        await Board.flip(st); checkCancel(my);
        const ml = Engine.hasLine(st, HUM), ol = Engine.hasLine(st, AI);
        if (ml) Board.mark(Engine.allLineCells(st, HUM));
        if (ol) Board.mark(Engine.allLineCells(st, AI));
        if (ml && ol) { rec.result = 'draw'; setBanner('Il ribaltamento crea linee per entrambi: patta'); break; }
        if (ml) { rec.result = 'win'; break; }
        if (ol) { rec.result = 'loss'; break; }
        if (Engine.empties(st) === 0) { rec.result = 'draw'; break; }
        setBanner('');
      }
      scP = Solver.scores(st, HUM);
    }
  } catch (e) {
    if (e === CANCEL) { rec.result = 'cancel'; return rec; }
    throw e;
  }
  clearInterval(UI.tick); UI.pending = null; Board.setEnabled(st, false); UI.canArm = false; refreshSpecials();
  rec.tleft = UI.tleft; rec.endState = st;
  await sleep(rec.result === 'fail' ? 300 : 700);
  return rec;
}

function summarizeMoves(rec) {
  const counts = {}; let pts = 0, acc = 0;
  for (const m of rec.moves) { counts[m.cls] = (counts[m.cls] || 0) + 1; pts += LABEL[m.cls][3]; acc += LABEL[m.cls][2]; }
  return { counts, movePts: Math.max(0, pts), accuracy: rec.moves.length ? Math.round(acc / rec.moves.length) : 0 };
}
function chipsHtml(rec) { return `<div class="chips">${rec.moves.map((m) => `<div class="chip c-${m.cls}" title="${LABEL[m.cls][1]}">${LABEL[m.cls][0]}</div>`).join('')}</div>`; }
function countsHtml(counts) {
  return Object.keys(LABEL).filter((k) => counts[k]).map((k) => `<span class="pill c-${k}" style="padding:3px 9px;font-size:12px">${LABEL[k][0]} ${counts[k]}</span>`).join(' ');
}

// ======================================================================= Infinity
function levelCfg(L) {
  const pool = L <= 3 ? ['A'] : L <= 6 ? ['A', 'B'] : L <= 9 ? ['B'] : L <= 12 ? ['B', 'C'] : ['B', 'C', 'C'];
  const type = pool[Math.floor(Math.random() * pool.length)];
  const bl = [0.3, 0.24, 0.18, 0.14, 0.1, 0.07, 0.05, 0.03, 0.02, 0.01];
  return { type, blunder: L <= 10 ? bl[L - 1] : 0, total: Math.max(28, 80 - 5 * (L - 1)), inc: L <= 4 ? 3 : L <= 8 ? 2 : 1.5, goal: type === 'C' ? 'draw' : 'win' };
}
let lastStart = '';
function pickStart(type, L) {
  // nei primi livelli le partite sono piu' corte (distanza di vittoria minore)
  const maxN = L <= 2 ? 8 : L <= 4 ? 10 : 20;
  const all = DATA.starts[type];
  const dist = (p) => (p[1] > 0 ? ((42 - p[0].length + 1) >> 1) - p[1] + 1 : 0);
  let arr = type === 'C' ? all : all.filter((p) => dist(p) <= maxN);
  if (arr.length < 8) arr = all;
  let p; do { p = arr[Math.floor(Math.random() * arr.length)]; } while (p[0] === lastStart && arr.length > 1);
  lastStart = p[0]; return p;
}

let inRun = false;
async function runInfinity() {
  const useRes = Math.min(store.reserve, 2);
  store.reserve -= useRes; saveStore();
  const run = { level: 1, lives: 3 + useRes, score: 0, streak: 0, cleared: 0 };
  inRun = true;
  go('game');
  try {
    for (;;) {
      const L = run.level, lc = levelCfg(L);
      const start = pickStart(lc.type, L);
      const state = Engine.fromMoves(start[0]);
      $('gLabel').textContent = `Livello ${L}`; showLives(run.lives); $('gScore').textContent = run.score; $('gScoreL').textContent = 'Punti';
      $('gGoal').innerHTML = lc.goal === 'win' ? 'Obiettivo: <b>vinci</b>' : 'Obiettivo: <b>tieni la patta</b> (o vinci)';
      Board.setState(state); $('chips').innerHTML = ''; showBadge(null); setBanner(''); UI.clockOn = true; UI.tleft = lc.total; showClock();
      await showIntro({
        title: `Livello ${L}`,
        goal: lc.goal === 'win' ? 'Hai il vantaggio: <b>trasformalo in vittoria</b>.' : 'La posizione è in equilibrio: <b>tieni la patta</b>. Se l\'avversario sbaglia, vinci.',
        list: [`Orologio: <b>${lc.total} s</b> per tutta la partita, +${lc.inc} s a mossa`, `Avversario: ${lc.blunder === 0 ? 'perfetto' : 'sbaglia circa una mossa su ' + Math.round(1 / lc.blunder)}`, 'Una Gravità e un Intruso a disposizione'],
      });
      const rec = await playMatch({ state, blunder: lc.blunder, clock: { total: lc.total, inc: lc.inc }, specials: true, goal: lc.goal, src: 'inf' });
      if (rec.result === 'cancel') return;
      const ms = summarizeMoves(rec);
      let cleared = false, lifeLost = false, replay = true;
      if (rec.result === 'win') cleared = true;
      else if (rec.result === 'draw' && lc.goal === 'draw') cleared = true;
      else if (rec.result === 'loss' || rec.result === 'timeout') lifeLost = true;
      const rows = []; let total = 0;
      rows.push([`Mosse (${rec.moves.length}) · precisione ${ms.accuracy}%`, ms.movePts]); total += ms.movePts;
      let base = 0, timeB = 0, mult = 1;
      if (cleared) {
        base = (rec.result === 'win' ? 100 : 60) * L; rows.push([rec.result === 'win' ? `Vittoria (100 × livello ${L})` : `Patta tenuta (60 × livello ${L})`, base]);
        timeB = rec.result === 'win' ? Math.round(rec.tleft) : 0; if (timeB) rows.push([`Tempo residuo (${Math.round(rec.tleft)} s)`, timeB]);
        mult = Math.min(3, 1 + 0.25 * run.streak);
        total = Math.round((total + base + timeB) * mult);
        if (mult > 1) rows.push([`Serie: ${run.streak} ${run.streak === 1 ? 'livello' : 'livelli'} di fila`, '×' + mult.toFixed(2)]);
      }
      run.score += total;
      if (cleared) { run.streak++; run.cleared++; run.level++; if (run.level % 5 === 1 && run.lives < 5) run.lives++; replay = false; }
      else { run.streak = 0; if (lifeLost) run.lives--; }
      if (run.score > store.best) store.best = run.score;
      if (run.cleared > store.bestLevel) store.bestLevel = run.cleared;
      saveStore();
      $('gScore').textContent = run.score; showLives(run.lives);
      const head = rec.result === 'win' ? ['Vittoria', 'w'] : rec.result === 'timeout' ? ['Tempo scaduto', 'l'] : rec.result === 'loss' ? ['Sconfitta', 'l'] : cleared ? ['Patta tenuta', 'd'] : ['Patta', 'd'];
      const note = rec.result === 'draw' && !cleared ? 'Livello da rigiocare: serviva vincere. Nessuna vita persa.' : lifeLost ? 'Perdi una vita e rigiochi il livello.' : cleared ? (L % 5 === 0 ? 'Vita bonus guadagnata!' : '') : '';
      const over = run.lives <= 0;
      const html = `<h3 class="res-h ${head[1]}">${head[0]}</h3>
        <div class="acc"><b>${ms.accuracy}%</b><small>precisione</small></div>${chipsHtml(rec)}<div>${countsHtml(ms.counts)}</div>
        <div class="rows">${rows.map((r) => `<div class="rw"><span>${r[0]}</span><b class="${typeof r[1] === 'number' ? (r[1] > 0 ? 'pos' : '') : ''}">${typeof r[1] === 'number' && r[1] > 0 ? '+' : ''}${r[1]}</b></div>`).join('')}
        <div class="rw tot"><span>Totale livello</span><b>+${total}</b></div></div>
        ${rec.newRis ? `<p>📌 ${rec.newRis} ${rec.newRis === 1 ? 'nuovo Riscatto salvato' : 'nuovi Riscatti salvati'}</p>` : ''}
        ${note ? `<p>${note}</p>` : ''}
        ${over ? '' : `<button class="btn" id="bNext">${replay ? 'Rigioca il livello' : 'Livello ' + run.level}</button>`}
        <button class="btn alt row" id="bQuit">${over ? 'Fine serie' : 'Esci dalla serie'}</button>`;
      const act = await showSheet(html, { bNext: 'next', bQuit: 'quit' }, true);
      if (over || act === 'quit') {
        if (over || true) {
          await showSheet(`<h3 class="res-h ${over ? 'l' : 'd'}">Serie ${over ? 'finita' : 'interrotta'}</h3>
            <div class="rows"><div class="rw"><span>Livelli superati</span><b>${run.cleared}</b></div><div class="rw"><span>Punti</span><b>${run.score}</b></div>
            <div class="rw"><span>Record</span><b>${store.best}</b></div></div>
            <button class="btn" id="bAgain">Nuova serie</button><button class="btn alt row" id="bHome">Home</button>`, { bAgain: 'again', bHome: 'home' }).then((a) => { run.next = a; });
        }
        inRun = false;
        if (run.next === 'again') return runInfinity();
        go('home'); return;
      }
    }
  } catch (e) { if (e !== CANCEL) throw e; }
}

// ======================================================================= problemi
function puzCount() { return Object.keys(store.puz).length; }
function renderPuzzles() {
  const total = DATA.puzzles.length, done = puzCount();
  $('pTag').textContent = `${done} / ${total} risolti`;
  $('pFill').style.width = (done / total) * 100 + '%';
  const tiers = $('tiers'); tiers.innerHTML = '';
  for (let t = 1; t <= 10; t++) {
    const idx = DATA.puzzles.map((p, i) => (p[4] === t ? i : -1)).filter((i) => i >= 0);
    const d = idx.filter((i) => store.puz[i]).length;
    const b = document.createElement('button'); b.innerHTML = `<small>Livello</small><b>${t}</b><small>${d}/${idx.length}</small>`;
    if (t === renderPuzzles.tier) b.classList.add('on');
    b.onclick = () => { renderPuzzles.tier = t; renderPuzzles(); };
    tiers.appendChild(b);
  }
  const grid = $('pgrid'); grid.innerHTML = '';
  DATA.puzzles.forEach((p, i) => {
    if (p[4] !== renderPuzzles.tier) return;
    const b = document.createElement('button'); b.textContent = i + 1;
    const s = store.puz[i]; if (s) b.classList.add('s' + s);
    b.onclick = () => runPuzzle(i);
    grid.appendChild(b);
  });
}
renderPuzzles.tier = 1;

async function runPuzzle(i) {
  const [m, kind, n, only, tier] = DATA.puzzles[i];
  const state = Engine.fromMoves(m);
  go('game'); $('gLabel').textContent = `Problema ${i + 1} · liv. ${tier}`; showLives(null); $('gScoreL').textContent = 'Risolti'; $('gScore').textContent = puzCount();
  const E = Engine.empties(state);
  const total = kind === 'w' ? 14 + 7 * n : 18 + 3 * (E >> 1);
  UI.clockOn = true; UI.tleft = total; showClock(); Board.setState(state); $('chips').innerHTML = ''; showBadge(null); setBanner('');
  $('gGoal').innerHTML = kind === 'w' ? `Obiettivo: <b>vinci in ${n} mosse</b>` : 'Obiettivo: <b>tieni la patta</b>';
  await showIntro({
    title: `Problema ${i + 1}`,
    goal: kind === 'w' ? `C'è una sola mossa che conserva la vittoria. Trovala e <b>vinci in ${n} mosse</b>.` : 'Sei in difficoltà: una sola mossa tiene la patta. Trovala e resisti fino alla fine.',
    list: [`Tempo: <b>${total} s</b>`, 'Una mossa che peggiora il risultato chiude il problema', 'L\'avversario gioca sempre la difesa migliore'],
  });
  const rec = await playMatch({ state, blunder: 0, clock: { total, inc: 0 }, specials: false, goal: kind === 'w' ? 'win' : 'draw', failOnDrop: true, src: 'puz' });
  if (rec.result === 'cancel') return;
  const ms = summarizeMoves(rec);
  const solved = (kind === 'w' && rec.result === 'win') || (kind === 'd' && (rec.result === 'draw' || rec.result === 'win'));
  let stars = 0;
  if (solved) { stars = ms.counts.buona ? 2 : 3; const prev = store.puz[i] || 0; if (stars > prev) store.puz[i] = stars; saveStore(); $('gScore').textContent = puzCount(); }
  const head = solved ? ['Risolto', 'w'] : rec.result === 'timeout' ? ['Tempo scaduto', 'l'] : ['Non è la mossa giusta', 'l'];
  const nxt = DATA.puzzles.findIndex((p, k) => k > i && !store.puz[k]);
  const html = `<h3 class="res-h ${head[1]}">${head[0]}</h3>
    ${solved ? `<p style="font-size:26px;margin:2px 0;letter-spacing:4px;color:var(--amber)">${'★'.repeat(stars)}${'☆'.repeat(3 - stars)}</p>` : ''}
    ${chipsHtml(rec)}
    ${rec.fail ? `<p>La mossa giusta era in colonna <b>${rec.fail.goodCols.map((c) => c + 1).join(' o ')}</b> (evidenziata).</p>` : ''}
    ${rec.newRis ? `<p>📌 Salvato tra i Riscatti.</p>` : ''}
    ${solved && nxt >= 0 ? '<button class="btn" id="bNext">Prossimo problema</button>' : ''}
    <button class="btn ${solved && nxt >= 0 ? 'alt row' : ''}" id="bRetry">${solved ? 'Rigioca' : 'Riprova'}</button>
    <button class="btn alt row" id="bBack">Torna ai problemi</button>`;
  const act = await showSheet(html, { bNext: 'next', bRetry: 'retry', bBack: 'back' }, true);
  if (act === 'next') return runPuzzle(nxt);
  if (act === 'retry') return runPuzzle(i);
  go('puzzles');
}

// ======================================================================= riscatti
async function runRiscatti() {
  if (!store.ris.length) { toast('Nessun Riscatto da fare'); return; }
  go('game'); $('gLabel').textContent = 'Riscatto'; showLives(null); $('gScoreL').textContent = 'Riscattati'; $('gScore').textContent = store.risDone;
  $('chips').innerHTML = ''; UI.specialsOn = false; refreshSpecials();
  const my = ++matchToken;
  let idx = 0;
  try {
    while (store.ris.length) {
      if (idx >= store.ris.length) idx = 0;
      const r = store.ris[idx];
      const state = Engine.fromGrid(r.g, r.gg);
      UI.st = state;
      Board.setState(state); showBadge(null); setBanner(''); $('gGoal').innerHTML = `Trova la <b>mossa giusta</b> · ${store.ris.length} da fare`;
      UI.clockOn = true; UI.tleft = 20; showClock(); $('thinking').textContent = 'Analizzo la posizione…'; Board.setEnabled(state, false);
      const sc = await Solver.scores(state, HUM); checkCancel(my);
      $('thinking').textContent = '';
      Board.setEnabled(state, true);
      const choice = await humanInput(my); checkCancel(my);
      clearInterval(UI.tick); Board.setEnabled(state, false);
      const best = Math.max(...sc.filter((v) => v !== null));
      const goodCols = []; for (let c = 0; c < 7; c++) if (sc[c] !== null && Engine.sgn(sc[c]) === Engine.sgn(best)) goodCols.push(c);
      let okk = false, cls = null;
      if (!choice.timeout) { const rt = Engine.classifyPlain(sc, choice.col, state, HUM); cls = rt.cls; okk = cls === 'migliore' || cls === 'brillante' || cls === 'buona'; }
      Board.hintCols(goodCols);
      if (cls) showBadge(cls);
      let msg;
      if (okk) {
        store.ris.splice(idx, 1); store.risDone++;
        if (store.risDone % 3 === 0 && store.reserve < 3) { store.reserve++; msg = 'Riscattato! +1 vita di riserva'; } else msg = 'Riscattato!';
      } else { msg = choice.timeout ? 'Tempo scaduto' : 'Non ancora: resta tra i Riscatti'; idx++; }
      saveStore(); $('gScore').textContent = store.risDone;
      setBanner(`<b>${msg}</b> · colonne giuste evidenziate`);
      await sleep(okk ? 1300 : 2200); checkCancel(my);
    }
    await showSheet(`<h3 class="res-h w">Tutto riscattato</h3><p>Non hai più errori da recuperare. Gioca ancora e torneranno quelli nuovi.</p><button class="btn" id="bOk">Home</button>`, { bOk: 1 });
    go('home');
  } catch (e) { if (e !== CANCEL) throw e; }
}

// ======================================================================= navigazione
function go(id) {
  for (const s of document.querySelectorAll('.screen')) s.classList.toggle('on', s.id === id);
  if (id === 'home') { matchToken++; clearInterval(UI.tick); UI.pending = null; refreshHome(); }
  if (id === 'puzzles') { matchToken++; clearInterval(UI.tick); UI.pending = null; renderPuzzles(); }
  if (id === 'riscatti') { $('rTodo').textContent = store.ris.length; $('rDone').textContent = store.risDone; $('rRes').textContent = store.reserve; }
  $('intro').classList.remove('on'); $('sheet').classList.remove('on'); $('peekBtn').style.display = 'none';
}
function refreshHome() {
  $('hBest').textContent = store.best; $('hLvl').textContent = store.bestLevel; $('hRes').textContent = store.reserve;
  $('puzSub').textContent = `${puzCount()} / ${DATA.puzzles.length} risolti`;
  $('risSub').textContent = store.ris.length ? `${store.ris.length} ${store.ris.length === 1 ? 'errore da riscattare' : 'errori da riscattare'}` : 'Nessuno da fare: gli errori delle partite arrivano qui';
}
$('goInf').onclick = () => runInfinity();
$('goPuz').onclick = () => go('puzzles');
$('goRis').onclick = () => go('riscatti');
$('goRules').onclick = () => $('rules').classList.add('on');
$('rulesOk').onclick = () => $('rules').classList.remove('on');
$('pBack').onclick = () => go('home');
$('rBack').onclick = () => go('home');
$('rStart').onclick = () => runRiscatti();
$('gBack').onclick = () => {
  const wasPuz = $('gLabel').textContent.startsWith('Problema');
  const wasRis = $('gLabel').textContent === 'Riscatto';
  inRun = false; matchToken++; go(wasPuz ? 'puzzles' : wasRis ? 'riscatti' : 'home');
};
$('pNext').onclick = () => { const i = DATA.puzzles.findIndex((p, k) => !store.puz[k]); runPuzzle(i < 0 ? 0 : i); };

// ======================================================================= avvio
loadStore();
if (!store.seeded) {
  // tre Riscatti d'esempio presi dai problemi piu' facili, cosi' la sezione si puo' provare subito
  const ex = [0, 1, 2].map((i) => DATA.puzzles[i]);
  for (const p of ex) { const s = Engine.fromMoves(p[0]); store.ris.push({ g: Engine.gridString(s), gg: 0, src: 'demo' }); }
  store.seeded = true; saveStore();
}
refreshHome();
window.__c4 = { Engine, Solver, Board, UI, store, runInfinity, runPuzzle, runRiscatti, go, playMatch,
  tap: (c, special) => { if (UI.pending) { if (special) { UI.armed = special; } const p = UI.pending; UI.pending = null; p({ col: c, special: UI.armed }); return true; } return false; },
  waiting: () => !!UI.pending };
