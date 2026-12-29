// engine2.js - regole, valutazione esatta e giudizio delle mosse. Nessun DOM: gira in pagina, in worker e nei test.
(function () {
  'use strict';
  const W = 7, H = 6;
  const HUM = 1, AI = 2, NEU = 3;

  // Stato logico "dal muro": cols[c][i] e' l'i-esimo disco della colonna a partire dal lato verso cui cade.
  // g indica solo l'orientamento della gravita' (0 = verso il basso, 1 = verso l'alto): non cambia le regole.
  function newState() { return { cols: [[], [], [], [], [], [], []], g: 0 }; }
  function clone(s) { return { cols: s.cols.map((c) => c.slice()), g: s.g }; }
  function empties(s) { let n = 0; for (const c of s.cols) n += c.length; return 42 - n; }
  function legal(s) { const r = []; for (let c = 0; c < W; c++) if (s.cols[c].length < H) r.push(c); return r; }
  function drop(s, c, v) { s.cols[c].push(v); return s.cols[c].length - 1; }
  function cell(s, c, r) {
    if (c < 0 || c >= W || r < 0) return 0;
    const v = s.cols[c][r];
    return v === undefined ? 0 : v;
  }
  const DIRS = [[1, 0], [0, 1], [1, 1], [1, -1]];
  // Celle della linea di quattro (o piu') che passa per (c,r) per il giocatore pl; [] se non c'e'.
  function lineCellsAt(s, c, r, pl) {
    for (const [dc, dr] of DIRS) {
      const run = [[c, r]];
      for (const sg of [-1, 1]) {
        let cc = c + sg * dc, rr = r + sg * dr;
        while (cell(s, cc, rr) === pl) { run.push([cc, rr]); cc += sg * dc; rr += sg * dr; }
      }
      if (run.length >= 4) return run;
    }
    return [];
  }
  function winAt(s, c, r, pl) { return lineCellsAt(s, c, r, pl).length >= 4; }
  function allLineCells(s, pl) {
    const out = [], seen = new Set();
    for (let c = 0; c < W; c++) for (let r = 0; r < s.cols[c].length; r++) {
      if (s.cols[c][r] !== pl) continue;
      for (const [cc, rr] of lineCellsAt(s, c, r, pl)) { const k = cc * 10 + rr; if (!seen.has(k)) { seen.add(k); out.push([cc, rr]); } }
    }
    return out;
  }
  function hasLine(s, pl) {
    for (let c = 0; c < W; c++) for (let r = 0; r < s.cols[c].length; r++) if (s.cols[c][r] === pl && winAt(s, c, r, pl)) return true;
    return false;
  }
  // Gravita': ogni colonna si ribalta (i dischi cadono dall'altra parte conservando l'ordine visivo).
  function flip(s) { for (const col of s.cols) col.reverse(); s.g ^= 1; }

  function fromMoves(str) {
    const s = newState();
    const n = str.length;
    const hm = n % 2 === 0 ? 0 : 1;
    for (let i = 0; i < n; i++) drop(s, +str[i], i % 2 === hm ? HUM : AI);
    return s;
  }
  function gridString(s) {
    let o = '';
    for (let c = 0; c < W; c++) for (let r = 0; r < H; r++) o += s.cols[c][r] || 0;
    return o;
  }
  function fromGrid(str, g) {
    const s = newState();
    for (let c = 0; c < W; c++) for (let r = 0; r < H; r++) { const v = +str[c * H + r]; if (v) s.cols[c].push(v); }
    s.g = g || 0;
    return s;
  }

  function bits(s, mover) {
    let pos = 0n, mask = 0n, neu = 0n, nn = 0;
    for (let c = 0; c < W; c++) {
      const col = s.cols[c];
      for (let r = 0; r < col.length; r++) {
        const b = 1n << BigInt(c * 7 + r);
        mask |= b;
        if (col[r] === mover) pos |= b;
        else if (col[r] === NEU) { neu |= b; nn++; }
      }
    }
    if (nn > 1) throw new Error('al massimo una pedina neutra');
    return { pos, mask, neu };
  }

  function makeSolver(ex) {
    return {
      scores(pos, mask, neu) {
        ex.scores_pos(pos, mask, neu);
        const o = new Int32Array(ex.memory.buffer, ex.out_ptr(), 7);
        return Array.from(o, (v) => (v === -99 ? null : v));
      },
      solve(pos, mask, neu) { return ex.solve_pos(pos, mask, neu); },
      reset() { ex.tt_reset(); },
    };
  }

  function plainScores(solver, s, mover) {
    const b = bits(s, mover);
    return solver.scores(b.pos, b.mask, b.neu);
  }
  function solveFor(solver, s, mover) {
    const b = bits(s, mover);
    return solver.solve(b.pos, b.mask, b.neu);
  }

  const sgn = (x) => (x > 0 ? 1 : x < 0 ? -1 : 0);
  // Numero di mosse proprie per vincere (score > 0) / numero di mosse avversarie per vincere (score < 0).
  const winN = (score, E) => ((E + 1) >> 1) - score + 1;
  const loseN = (score, E) => (E >> 1) + 1 + score;

  function threatCols(s, pl) {
    const t = [];
    for (const c of legal(s)) { const u = clone(s); const r = drop(u, c, pl); if (winAt(u, c, r, pl)) t.push(c); }
    return t;
  }

  // Giudizio di una mossa normale. sc = punteggi esatti di tutte le colonne prima della mossa.
  function classifyPlain(sc, col, s, mover) {
    const E = empties(s);
    let best = -Infinity;
    for (const v of sc) if (v !== null && v > best) best = v;
    const ch = sc[col];
    const bs = sgn(best), cs = sgn(ch);
    let keep = 0;
    for (const v of sc) if (v !== null && sgn(v) === bs) keep++;
    const base = { best, chosen: ch, keep, E };
    if (ch === best) {
      let cls = 'migliore';
      const u = clone(s); const r = drop(u, col, mover);
      const immediate = winAt(u, col, r, mover);
      const forced = threatCols(s, 3 - mover).length > 0;
      const nleg = sc.filter((v) => v !== null).length;
      if (bs >= 0 && keep === 1 && !immediate && !forced && nleg > 1) {
        let deep;
        if (bs > 0) deep = winN(best, E) >= 4;
        else {
          let minL = 99;
          for (const v of sc) if (v !== null && v < 0) minL = Math.min(minL, loseN(v, E));
          deep = minL >= 3;
        }
        if (deep) cls = 'brillante';
      }
      return Object.assign(base, { cls });
    }
    if (cs === bs) return Object.assign(base, { cls: 'buona' });
    return Object.assign(base, { cls: bs - cs === 1 ? 'imprecisione' : 'svista' });
  }

  // --- Mosse speciali -------------------------------------------------------------
  // Valore (dal punto di vista di chi muove, stessa scala dei punteggi normali) di "gioco la colonna col
  // e annuncio la Gravita'": dopo la risposta avversaria la scacchiera si ribalta.
  function valueGrav(solver, s, col, me) {
    const E = empties(s), opp = 3 - me;
    const t = clone(s);
    const r0 = drop(t, col, me);
    if (winAt(t, col, r0, me)) return (E + 1) >> 1;
    const replies = legal(t);
    if (!replies.length) return 0;
    let worst = Infinity;
    for (const rc of replies) {
      const u = clone(t);
      const rr = drop(u, rc, opp);
      let v;
      if (winAt(u, rc, rr, opp)) v = -(E >> 1);
      else {
        flip(u);
        const ml = hasLine(u, me), ol = hasLine(u, opp);
        const E2 = E - 2;
        if (ml && ol) v = 0;
        else if (ml) v = (E2 + 1) >> 1;
        else if (ol) v = -((E2 + 1) >> 1);
        else if (E2 === 0) v = 0;
        else v = solveFor(solver, u, me);
      }
      if (v < worst) worst = v;
    }
    return worst;
  }

  // "Gioco la colonna col e cade un Intruso (pedina neutra) in una colonna a caso": esiti per ogni colonna d'arrivo.
  function valueIntruder(solver, s, col, me) {
    const E = empties(s), opp = 3 - me;
    const t = clone(s);
    const r0 = drop(t, col, me);
    if (winAt(t, col, r0, me)) return { vals: [(E + 1) >> 1], mean: 1, min: 1 };
    const ks = legal(t);
    if (!ks.length) return { vals: [0], mean: 0, min: 0 };
    const vals = [];
    for (const k of ks) {
      const u = clone(t);
      drop(u, k, NEU);
      if (E - 2 === 0) vals.push(0);
      else vals.push(-solveFor(solver, u, opp));
    }
    const signs = vals.map(sgn);
    return { vals, mean: signs.reduce((a, b) => a + b, 0) / signs.length, min: Math.min(...signs) };
  }


  // Punteggi per chi RISPONDE a una Gravita' annunciata: dopo la sua mossa la scacchiera si ribalta.
  // s = posizione dopo la mossa di chi ha armato; `mover` risponde. Stessa scala dei punteggi normali.
  function scoresWithFlip(solver, s, mover) {
    const E = empties(s), opp = 3 - mover;
    const out = [null, null, null, null, null, null, null];
    for (const c of legal(s)) {
      const u = clone(s);
      const r = drop(u, c, mover);
      let v;
      if (winAt(u, c, r, mover)) v = (E + 1) >> 1;
      else if (E - 1 === 0) v = 0;
      else {
        flip(u);
        const ml = hasLine(u, mover), ol = hasLine(u, opp);
        if (ml && ol) v = 0;
        else if (ml) v = (E + 1) >> 1;
        else if (ol) v = -(E >> 1);
        else v = -solveFor(solver, u, opp);
      }
      out[c] = v;
    }
    return out;
  }

  function classifySpecial(kind, best, val) {
    const bs = sgn(best);
    if (kind === 'grav') {
      const cs = sgn(val);
      if (cs > bs) return 'brillante';
      if (val >= best) return 'migliore';
      if (cs === bs) return 'buona';
      return bs - cs === 1 ? 'imprecisione' : 'svista';
    }
    const x = val.mean;
    if (x >= bs + 0.5) return 'brillante';
    if (x > bs + 0.05) return 'migliore';
    if (x >= bs - 0.05) return 'buona';
    return bs - x < 0.75 ? 'imprecisione' : 'svista';
  }

  // Scelta dell'avversario: gioca la mossa migliore; con probabilita' `blunder` ne sceglie una peggiore.
  function aiPick(sc, blunder, rnd) {
    let best = -Infinity;
    for (const v of sc) if (v !== null && v > best) best = v;
    const bestCols = [], worse = [];
    const pref = [3, 2, 4, 1, 5, 0, 6];
    for (const c of pref) { if (sc[c] === null) continue; if (sc[c] === best) bestCols.push(c); else worse.push(c); }
    if (worse.length && rnd() < blunder) return worse[Math.floor(rnd() * worse.length)];
    // fra le migliori: preferisce il centro ma non sempre
    return rnd() < 0.7 ? bestCols[0] : bestCols[Math.floor(rnd() * bestCols.length)];
  }

  const api = {
    W, H, HUM, AI, NEU,
    newState, clone, empties, legal, drop, cell, lineCellsAt, winAt, allLineCells, hasLine, flip,
    fromMoves, gridString, fromGrid, bits, makeSolver, plainScores, solveFor,
    sgn, winN, loseN, threatCols, classifyPlain, valueGrav, valueIntruder, scoresWithFlip, classifySpecial, aiPick,
  };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  else globalThis.Engine = api;
})();
