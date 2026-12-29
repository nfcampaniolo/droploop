// Unisce i file generati, sceglie le quote, ordina per difficolta' e verifica ogni posizione con il solutore WASM.
const fs = require('fs');
const E = require('../web/engine2.js');
(async () => {
  const bytes = fs.readFileSync(__dirname + '/../solver/solver.wasm');
  const { instance } = await WebAssembly.instantiate(bytes, {});
  const solver = E.makeSolver(instance.exports);
  let seed = 4242; const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };

  const lines = ['out1.txt', 'out2.txt'].flatMap((f) => fs.readFileSync(__dirname + '/' + f, 'utf8').trim().split('\n')).filter((l) => l[0] === 'P')
    .concat(['st1.txt', 'st2.txt'].flatMap((f) => fs.readFileSync(__dirname + '/' + f, 'utf8').trim().split('\n')).filter((l) => l[0] === 'S'));
  const fromStFile = (ln, idx) => idx;
  const puz = [], starts = { A: [], B: [], C: [] };
  const seenKey = new Set();
  for (const ln of lines) {
    const f = ln.split(' ');
    if (f[0] === 'P') {
      const [, kind, mv, own, only, best, Ee] = f;
      const key = mv; if (seenKey.has(key)) continue; seenKey.add(key);
      puz.push({ m: mv, k: kind, n: +own, o: +only, b: +best, e: +Ee });
    } else if (f[0] === 'S') {
      const [, t, mv, best, kwin, kdraw, Ee] = f;
      if (seenKey.has(mv)) continue; seenKey.add(mv);
      starts[t].push({ m: mv, b: +best, kw: +kwin, kd: +kdraw, e: +Ee });
    }
  }
  const shuffle = (a) => { for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(rnd() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; };

  // quote per numero di mosse (vittoria) e patte
  const quota = { 2: 60, 3: 100, 4: 110, 5: 110, 6: 100, 7: 90, 8: 80, 9: 60, 10: 40, 11: 25, 12: 25 };
  const chosen = [];
  const byN = {};
  for (const p of shuffle(puz.filter((p) => p.k === 'w'))) {
    const n = Math.min(p.n, 12);
    if (!quota[n]) continue;
    byN[n] = byN[n] || 0;
    if (byN[n] < quota[n]) { byN[n]++; chosen.push(p); }
  }
  const draws = shuffle(puz.filter((p) => p.k === 'd')).slice(0, 200);
  chosen.push(...draws);

  const diff = (p) => (p.k === 'w' ? p.n + 2 * (p.o - 1) + (p.e >= 24 ? 1 : 0) : 3 + p.n * 0.5 + 1.5 * (p.o - 1));
  for (const p of chosen) p.d = diff(p) + rnd() * 0.01;
  chosen.sort((a, b) => a.d - b.d);
  chosen.forEach((p, i) => { p.t = 1 + Math.floor((i * 10) / chosen.length); });

  // verifica indipendente con il solutore WASM
  let bad = 0;
  function verifyPuzzle(p) {
    const s = E.fromMoves(p.m);
    solver.reset();
    const sc = E.plainScores(solver, s, E.HUM);
    const best = Math.max(...sc.filter((v) => v !== null));
    const keepW = sc.filter((v) => v !== null && v > 0).length;
    const keepD = sc.filter((v) => v !== null && v >= 0).length;
    if (p.k === 'w') { if (!(best > 0 && keepW === 1)) return 'non unica/vincente'; }
    else if (!(best === 0 && keepD === 1)) return 'patta non unica';
    // sequenza principale con entrambi i lati ottimi: conta le mosse proprie
    const t = E.clone(s);
    let mover = E.HUM, own = 0, safety = 0;
    while (safety++ < 45) {
      const sc2 = E.plainScores(solver, t, mover);
      let bestv = -99, bc = -1;
      for (const c of [3, 2, 4, 1, 5, 0, 6]) if (sc2[c] !== null && sc2[c] > bestv) { bestv = sc2[c]; bc = c; }
      if (bc < 0) break;
      if (mover === E.HUM) own++;
      const r = E.drop(t, bc, mover);
      if (E.winAt(t, bc, r, mover)) { if (p.k === 'w' && mover !== E.HUM) return 'vince l\'avversario'; if (p.k === 'w' && own !== p.n) return `N diverso ${own} vs ${p.n}`; return null; }
      mover = 3 - mover;
    }
    if (p.k === 'w') return 'nessuna vittoria';
    return null;
  }
  for (const p of chosen) { const r = verifyPuzzle(p); if (r) { bad++; if (bad < 6) console.log('PROBLEMA', p.m, r); } }
  let badS = 0;
  for (const t of ['A', 'B', 'C']) for (const p of starts[t]) {
    const s = E.fromMoves(p.m); solver.reset();
    const sc = E.plainScores(solver, s, E.HUM);
    const best = Math.max(...sc.filter((v) => v !== null));
    const kw = sc.filter((v) => v !== null && v > 0).length, kd = sc.filter((v) => v !== null && v === 0).length;
    const okk = t === 'A' ? best > 0 && kw >= 3 : t === 'B' ? best > 0 && kw >= 1 && kw <= 2 : best === 0 && kd >= 1 && kd <= 2;
    if (!okk) badS++;
  }
  console.log('problemi scelti:', chosen.length, '(vittoria', chosen.length - draws.length, ', patta', draws.length, ') errori di verifica:', bad);
  for (const t of ['A','B']) { const h = {}; starts[t].forEach((p) => { const n = ((p.e + 1) >> 1) - p.b + 1; h[n] = (h[n] || 0) + 1; }); console.log('distanza di vittoria partenze', t, JSON.stringify(h)); }
  console.log('partenze:', Object.fromEntries(Object.entries(starts).map(([k, v]) => [k, v.length])), 'errori di verifica:', badS);
  const tiers = {}; chosen.forEach((p) => { tiers[p.t] = (tiers[p.t] || 0) + 1; });
  console.log('per tier:', JSON.stringify(tiers));
  const out = {
    puzzles: chosen.map((p) => [p.m, p.k, p.n, p.o, p.t]),
    starts: Object.fromEntries(['A', 'B', 'C'].map((t) => [t, shuffle(starts[t]).slice(0, 200).map((p) => [p.m, p.b, p.kw, p.kd])])),
  };
  fs.writeFileSync(__dirname + '/data.json', JSON.stringify(out));
  console.log('data.json', fs.statSync(__dirname + '/data.json').size, 'byte');
  process.exit(bad || badS ? 1 : 0);
})();
