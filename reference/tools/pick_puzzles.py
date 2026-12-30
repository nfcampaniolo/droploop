"""Sceglie i 1000 problemi dai candidati di MakePuzzles.cs e scrive catena_data.json. Uso: python3 pick_puzzles.py candidati*.txt
Difficolta' = quanto e' nascosta la prima mossa + quanto lo sono le altre sulla linea perfetta + due punti per mossa di lunghezza. Dal piu' facile al piu' difficile, 100 per grado, circa un quinto patte."""
import json, os, random, sys
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Resources', 'catena_data.json')
random.seed(7); seen, pool = set(), []
for path in sys.argv[1:]:
    for line in open(path):
        f = line.split()
        if len(f) != 9 or f[0] != 'P': continue
        g = f[8]; key = min(g, ''.join(g[c * 6:c * 6 + 6] for c in range(6, -1, -1)))          # specchiate = uguali
        if key in seen: continue
        seen.add(key); n, only, first, total, crit = map(int, f[3:8])
        pool.append(dict(m=f[2], k=f[1], n=n, o=only, d=2 * (first - 1) + total + 2 * n + random.random() * .01))
wins = sorted((p for p in pool if p['k'] == 'w'), key=lambda p: p['d']); draws = sorted((p for p in pool if p['k'] == 'd'), key=lambda p: p['d'])
def spread(l, k):
    """k elementi su tutta la scala: piu' fitti in basso, dove i candidati sono pochi e servono gradini piccoli."""
    top = l[int(len(l) * .97) - 1]['d']; low = l[0]['d']; out, used = [], set()
    for i in range(k):
        want = low + (top - low) * (i / (k - 1)) ** 1.4
        j = min((j for j in range(len(l)) if j not in used), key=lambda j: abs(l[j]['d'] - want)); used.add(j); out.append(l[j])
    return out
chosen = sorted(spread(wins, 800) + spread(draws, 200), key=lambda p: p['d'])
for i, p in enumerate(chosen): p['t'] = 1 + i // 100
json.dump({'puzzles': [{k: p[k] for k in 'mknot'} for p in chosen]}, open(OUT, 'w'), separators=(',', ':'))
print(len(pool), 'candidati ->', len(chosen))
for t in range(1, 11):
    q = [p for p in chosen if p['t'] == t]; print(t, 'difficolta %.0f-%.0f' % (q[0]['d'], q[-1]['d']), 'mosse medie %.1f' % (sum(p['n'] for p in q) / 100), 'patte', sum(p['k'] == 'd' for p in q))
