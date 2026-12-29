// Test dell'engine JS contro un minimax indipendente (E <= 11): regole, ponte verso i bitboard,
// Gravita', Intruso, classificazione.
const fs = require('fs');
const E = require('../web/engine2.js');
const { HUM, AI, NEU } = E;

let fails = 0, checks = 0;
function ok(cond, msg) { checks++; if (!cond) { fails++; if (fails < 15) console.log('FALLITO:', msg); } }

async function main() {
  const bytes = fs.readFileSync(__dirname + '/../solver/solver.wasm');
  const { instance } = await WebAssembly.instantiate(bytes, {});
  const solver = E.makeSolver(instance.exports);

  // --- brute force indipendente
  function bf(s, mover, alpha, beta) {
    const e = E.empties(s);
    if (e === 0) return 0;
    let best = -1e9;
    for (const c of E.legal(s)) {
      const u = E.clone(s);
      const r = E.drop(u, c, mover);
      let v;
      if (E.winAt(u, c, r, mover)) v = (e + 1) >> 1;
      else v = e - 1 === 0 ? 0 : -bf(u, 3 - mover, -beta, -alpha);
      if (v > best) best = v;
      if (best > alpha) alpha = best;
      if (alpha >= beta) break;
    }
    return best;
  }
  const bfScore = (s, m) => bf(s, m, -100, 100);

  let seed = 987654321;
  const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
  const ri = (n) => Math.floor(rnd() * n);

  function randomState(targetE, withNeutral) {
    for (;;) {
      const s = E.newState();
      let mover = HUM, okp = true, neutralDone = !withNeutral;
      const neutralAt = 6 + ri(Math.max(1, 42 - targetE - 8));
      let placed = 0;
      while (E.empties(s) > targetE) {
        if (!neutralDone && placed >= neutralAt) {
          const l = E.legal(s); E.drop(s, l[ri(l.length)], NEU); neutralDone = true; continue;
        }
        const l = E.legal(s);
        if (!l.length) { okp = false; break; }
        const c = l[ri(l.length)];
        const r = E.drop(s, c, mover);
        placed++;
        if (E.winAt(s, c, r, mover)) { okp = false; break; }
        mover = 3 - mover;
      }
      if (okp && E.empties(s) === targetE) return { s, mover };
    }
  }

  // 1. regole di base della gravita'
  {
    const s = E.newState();
    s.cols[0] = [1, 2, 2];
    E.flip(s);
    ok(JSON.stringify(s.cols[0]) === '[2,2,1]' && s.g === 1, 'flip inverte la colonna');
    E.flip(s);
    ok(JSON.stringify(s.cols[0]) === '[1,2,2]' && s.g === 0, 'doppio flip = identita');
    // quattro in fila orizzontale creato dal ribaltamento: umani sul disco piu' alto di 4 colonne diverse
    const t = E.newState();
    t.cols[0] = [2, 1]; t.cols[1] = [1]; t.cols[2] = [2, 2, 1]; t.cols[3] = [2, 1];
    ok(!E.hasLine(t, HUM), 'prima del ribaltamento nessuna linea');
    E.flip(t);
    ok(E.hasLine(t, HUM), 'dopo il ribaltamento nasce la linea umana');
    ok(!E.hasLine(t, AI), 'e nessuna linea avversaria');
    // ordine visivo conservato: stack [a,b,c] dal basso resta a<b<c salendo dopo il flip (indice dal muro invertito)
    const u = E.newState(); u.cols[2] = [1, 2, 1, 2];
    const before = u.cols[2].slice();
    E.flip(u);
    ok(JSON.stringify(u.cols[2]) === JSON.stringify(before.slice().reverse()), 'ordine invertito rispetto al muro');
  }

  // 2. ponte bitboard: punteggi del solutore == brute force (con e senza neutra)
  let n2 = 0;
  for (let t = 0; t < 400; t++) {
    const e = 2 + ri(10);
    const { s, mover } = randomState(e, t % 3 === 0);
    solver.reset();
    const sc = E.plainScores(solver, s, mover);
    for (let c = 0; c < 7; c++) {
      if (s.cols[c].length >= 6) { ok(sc[c] === null, 'colonna piena illegale'); continue; }
      const u = E.clone(s); const r = E.drop(u, c, mover);
      const ee = E.empties(s);
      const v = E.winAt(u, c, r, mover) ? (ee + 1) >> 1 : ee - 1 === 0 ? 0 : -bfScore(u, 3 - mover);
      ok(sc[c] === v, `score colonna ${c} (E=${ee}, neu=${s.cols.some((cl) => cl.includes(NEU))}) solutore=${sc[c]} brute=${v}`);
    }
    n2++;
  }

  // 3. Gravita' armata: valueGrav == brute force sulla stessa definizione
  function bruteGrav(s, col, me) {
    const e = E.empties(s), opp = 3 - me;
    const t = E.clone(s); const r0 = E.drop(t, col, me);
    if (E.winAt(t, col, r0, me)) return (e + 1) >> 1;
    const reps = E.legal(t);
    if (!reps.length) return 0;
    let worst = 1e9;
    for (const rc of reps) {
      const u = E.clone(t); const rr = E.drop(u, rc, opp);
      let v;
      if (E.winAt(u, rc, rr, opp)) v = -(e >> 1);
      else {
        E.flip(u);
        const ml = E.hasLine(u, me), ol = E.hasLine(u, opp), e2 = e - 2;
        if (ml && ol) v = 0; else if (ml) v = (e2 + 1) >> 1; else if (ol) v = -((e2 + 1) >> 1);
        else v = e2 === 0 ? 0 : bfScore(u, me);
      }
      if (v < worst) worst = v;
    }
    return worst;
  }
  let n3 = 0, flipChanges = 0;
  for (let t = 0; t < 250; t++) {
    const e = 4 + ri(8);
    const { s, mover } = randomState(e, false);
    solver.reset();
    for (const c of E.legal(s)) {
      const a = E.valueGrav(solver, s, c, mover), b = bruteGrav(s, c, mover);
      ok(a === b, `valueGrav col ${c} E=${e}: engine=${a} brute=${b}`);
      n3++;
    }
    const sc = E.plainScores(solver, s, mover);
    for (const c of E.legal(s)) if (E.valueGrav(solver, s, c, mover) !== sc[c]) flipChanges++;
  }

  // 4. Intruso: valueIntruder == brute force
  function bruteIntr(s, col, me) {
    const e = E.empties(s), opp = 3 - me;
    const t = E.clone(s); const r0 = E.drop(t, col, me);
    if (E.winAt(t, col, r0, me)) return { mean: 1, min: 1 };
    const ks = E.legal(t);
    if (!ks.length) return { mean: 0, min: 0 };
    const vals = [];
    for (const k of ks) {
      const u = E.clone(t); E.drop(u, k, NEU);
      vals.push(e - 2 === 0 ? 0 : -bfScore(u, opp));
    }
    const sg = vals.map(E.sgn);
    return { mean: sg.reduce((a, b) => a + b, 0) / sg.length, min: Math.min(...sg), vals };
  }
  let n4 = 0;
  for (let t = 0; t < 200; t++) {
    const e = 4 + ri(8);
    const { s, mover } = randomState(e, false);
    solver.reset();
    for (const c of E.legal(s)) {
      const a = E.valueIntruder(solver, s, c, mover), b = bruteIntr(s, c, mover);
      ok(Math.abs(a.mean - b.mean) < 1e-9 && a.min === b.min, `valueIntruder col ${c}: ${a.mean}/${a.min} vs ${b.mean}/${b.min}`);
      n4++;
    }
  }


  // 4b. risposta dell'avversario a una Gravita' annunciata: scoresWithFlip == brute force
  let n5 = 0;
  for (let t = 0; t < 200; t++) {
    const e = 4 + ri(8);
    const { s, mover } = randomState(e, false);
    solver.reset();
    const got = E.scoresWithFlip(solver, s, mover);
    const ee = E.empties(s), opp = 3 - mover;
    for (let c = 0; c < 7; c++) {
      if (s.cols[c].length >= 6) { ok(got[c] === null, 'colonna piena'); continue; }
      const u = E.clone(s); const r = E.drop(u, c, mover);
      let v;
      if (E.winAt(u, c, r, mover)) v = (ee + 1) >> 1;
      else if (ee - 1 === 0) v = 0;
      else {
        E.flip(u);
        const ml = E.hasLine(u, mover), ol = E.hasLine(u, opp);
        if (ml && ol) v = 0; else if (ml) v = (ee + 1) >> 1; else if (ol) v = -(ee >> 1);
        else v = -bfScore(u, opp);
      }
      ok(got[c] === v, `scoresWithFlip col ${c} E=${ee}: ${got[c]} vs ${v}`);
      n5++;
    }
  }

  // 5. classificazione: casi costruiti a mano
  {
    // il giocatore ha un tris orizzontale aperto: la colonna vincente e' "migliore", un'altra che spreca il vantaggio no
    const s = E.newState();
    s.cols[0] = [1]; s.cols[1] = [1]; s.cols[2] = [1]; s.cols[4] = [2]; s.cols[5] = [2];
    s.cols[3] = [2];
    solver.reset();
    const sc = E.plainScores(solver, s, HUM);
    const r = E.classifyPlain(sc, 3 - 0 === 3 ? 3 : 3, s, HUM);
    // colonna 3 e' occupata da un disco avversario (altezza 1): giocare su (3,1) non completa la linea alla riga 0
    ok(['migliore', 'buona', 'imprecisione', 'svista', 'brillante'].includes(r.cls), 'classe valida');
    // posizione con vittoria immediata: [1,1,1] sulla riga 0 e colonna 3 libera
    const t = E.newState();
    t.cols[0] = [1]; t.cols[1] = [1]; t.cols[2] = [1]; t.cols[4] = [2]; t.cols[5] = [2]; t.cols[6] = [2];
    solver.reset();
    const sc2 = E.plainScores(solver, t, HUM);
    const w = E.classifyPlain(sc2, 3, t, HUM);
    ok(w.cls === 'migliore', 'vittoria immediata = migliore (non brillante), cls=' + w.cls);
    const bad = E.classifyPlain(sc2, 0, t, HUM);
    ok(bad.cls === 'imprecisione' || bad.cls === 'svista' || bad.cls === 'buona', 'non vincere subito non e\' "migliore"');
    ok(bad.cls !== 'migliore' && bad.cls !== 'brillante', 'mossa sprecata non e\' ne migliore ne brillante: ' + bad.cls);
  }

  // 6. i giudizi si distribuiscono ragionevolmente su posizioni da gioco (nessuna classe mai impossibile)
  const hist = {};
  for (let t = 0; t < 300; t++) {
    const e = 10 + ri(12);
    const { s, mover } = randomState(e, false);
    solver.reset();
    const sc = E.plainScores(solver, s, mover);
    const c = E.legal(s)[ri(E.legal(s).length)];
    const r = E.classifyPlain(sc, c, s, mover);
    hist[r.cls] = (hist[r.cls] || 0) + 1;
  }

  console.log(`controlli: ${checks}, falliti: ${fails}`);
  console.log(`punteggi colonna: ${n2} posizioni | gravita: ${n3} mosse (differiscono dalla mossa normale: ${flipChanges}) | intruso: ${n4} mosse | risposta a gravita: ${n5} mosse`);
  console.log('distribuzione giudizi su mosse casuali:', JSON.stringify(hist));
  process.exit(fails ? 1 : 0);
}
main();
