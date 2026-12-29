// Generatore di problemi (vinci in N / tieni la patta) e di posizioni di partenza per Infinity.
// Ogni posizione e' risolta esattamente dal solutore; la soluzione non e' mai stimata.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#define TT_LOG 24
#include "../solver/solver.c"

typedef struct {
  u64 P[2];
  int h[7];
  int n, mover;
  char mv[64];
} G;

static u64 gmask(const G *g) { return g->P[0] | g->P[1]; }
static void gplay(G *g, int c) {
  u64 b = 1ULL << (c * 7 + g->h[c]);
  g->h[c]++;
  g->P[g->mover] |= b;
  g->mv[g->n++] = (char)('0' + c);
  g->mv[g->n] = 0;
  g->mover ^= 1;
}

static const int WGT[7] = {1, 2, 3, 4, 3, 2, 1};

// Partita casuale ma sensata: para le minacce, evita di regalare vittorie, preferisce il centro.
static int g_random(G *g, int discs) {
  memset(g, 0, sizeof *g);
  for (int i = 0; i < discs; i++) {
    u64 mask = gmask(g), poss = possible_mask(mask);
    u64 mine = g->P[g->mover], opp = g->P[g->mover ^ 1];
    if (win_cells(mine, mask) & poss) return 0;
    u64 wopp = win_cells(opp, mask) & poss;
    if (wopp & (wopp - 1)) return 0;
    int cand[7], w[7], nc = 0, tot = 0;
    for (int c = 0; c < 7; c++) {
      u64 m = poss & COLM(c);
      if (!m) continue;
      if (wopp && !(wopp & m)) continue;
      int wt = WGT[c];
      if (win_cells(opp, mask | m) & (m << 1)) wt = 0;
      if (wt == 0 && !wopp) continue;
      cand[nc] = c;
      w[nc] = wt ? wt : 1;
      tot += w[nc];
      nc++;
    }
    if (!nc) return 0;
    int r = rand() % tot, k = 0;
    while (r >= w[k]) { r -= w[k]; k++; }
    gplay(g, cand[k]);
  }
  u64 mask = gmask(g);
  if (win_cells(g->P[g->mover], mask) & possible_mask(mask)) return 0;
  return 1;
}

static u64 mirror_bits(u64 x) {
  u64 r = 0;
  for (int c = 0; c < 7; c++) r |= ((x >> (c * 7)) & 63ULL) << ((6 - c) * 7);
  return r;
}
static u64 canon_key(u64 pos, u64 mask) {
  u64 a = pos + mask, b = mirror_bits(pos) + mirror_bits(mask);
  return a < b ? a : b;
}

#define SEEN_MAX 400000
static u64 seen[SEEN_MAX];
static int nseen;
static int seen_has(u64 k) {
  for (int i = 0; i < nseen; i++) if (seen[i] == k) return 1;
  return 0;
}

// Sequenza principale: chi ha il tratto sceglie la mossa migliore, l'altro la miglior difesa.
// Conta i turni propri e quelli con una sola mossa che conserva l'esito.
static void analyze_pv(u64 pos, u64 mask, int target_sign, int *own_moves, int *only_moves, int maxown) {
  int own = 0, only = 0;
  int myturn = 1;
  u64 mp = pos, mm = mask;  // mp: pedine di chi deve muovere in questo momento
  for (int guard = 0; guard < 45; guard++) {
    u64 poss = possible_mask(mm);
    if (!poss) break;
    scores_pos(mp, mm, 0);
    int sc[7];
    memcpy(sc, out_buf, sizeof sc);
    int best = -1000, bc = -1;
    for (int i = 0; i < 7; i++) {
      int c = ORDER[i];
      if (sc[c] == ILLEGAL) continue;
      if (sc[c] > best) { best = sc[c]; bc = c; }
    }
    if (myturn) {
      int keep = 0;
      for (int c = 0; c < 7; c++) {
        if (sc[c] == ILLEGAL) continue;
        if (target_sign > 0 ? sc[c] > 0 : sc[c] >= 0) keep++;
      }
      if (keep == 1) only++;
      own++;
      if (own > maxown) break;
    }
    u64 m = possible_mask(mm) & COLM(bc);
    int E = 42 - popc(mm);
    (void)E;
    int wins = (win_cells(mp, mm) & m) != 0;
    u64 np = (mp ^ mm);
    mm |= m;
    mp = np;
    myturn ^= 1;
    if (wins) break;
  }
  *own_moves = own;
  *only_moves = only;
}

static void usage(void) { fprintf(stderr, "uso: gen seed secondi capN fileOut\n"); }

int main(int argc, char **argv) {
  if (argc < 5) { usage(); return 1; }
  srand(atoi(argv[1]));
  double limit = atof(argv[2]);
  int perN = atoi(argv[3]);
  FILE *fo = fopen(argv[4], "w");
  time_t t0 = time(0);
  int capW[16] = {0}, startCount[3] = {0, 0, 0};
  int capStart = argc > 5 ? atoi(argv[5]) : perN;
  int onlystarts = argc > 6 ? atoi(argv[6]) : 0;
  int drawCount = 0, capDraw = perN * 2;
  long tried = 0;
  while (difftime(time(0), t0) < limit) {
    int discs = onlystarts ? 14 + rand() % 7 : 14 + rand() % 17;  // 14..30
    G g;
    if (!g_random(&g, discs)) continue;
    u64 mask = gmask(&g), pos = g.P[g.mover], opp = g.P[g.mover ^ 1];
    u64 poss = possible_mask(mask);
    u64 wopp = win_cells(opp, mask) & poss;
    if (wopp) continue;  // minacce immediate: niente di istruttivo
    u64 ck = canon_key(pos, mask);
    if (seen_has(ck)) continue;
    tried++;
    scores_pos(pos, mask, 0);
    int sc[7];
    memcpy(sc, out_buf, sizeof sc);
    int best = -1000, kwin = 0, kdraw = 0, nleg = 0;
    for (int c = 0; c < 7; c++) {
      if (sc[c] == ILLEGAL) continue;
      nleg++;
      if (sc[c] > best) best = sc[c];
      if (sc[c] > 0) kwin++;
      if (sc[c] == 0) kdraw++;
    }
    int E = 42 - popc(mask);
    int used = 0;

    // --- posizioni di partenza per Infinity (14..20 pedine) ---
    if (discs <= 20) {
      int type = -1;
      int Nw = best > 0 ? ((E + 1) >> 1) - best + 1 : 0;  // mosse proprie per vincere con gioco ottimo
      if (best > 0 && kwin >= 3 && Nw >= 5) type = 0;                       // A: vantaggio ampio, partita non banale
      else if (best > 0 && kwin >= 1 && kwin <= 2 && Nw >= 4) type = 1;     // B: vantaggio stretto
      else if (best == 0 && kdraw >= 1 && kdraw <= 2 && E >= 20) type = 2;  // C: tenere la patta
      if (type >= 0 && startCount[type] < capStart) {
        startCount[type]++;
        used = 1;
        fprintf(fo, "S %c %s %d %d %d %d\n", "ABC"[type], g.mv, best, kwin, kdraw, E);
      }
    }

    // --- problemi (mossa unica) ---
    if (!onlystarts) {
      int keepW = 0, keepD = 0;
      for (int c = 0; c < 7; c++) {
        if (sc[c] == ILLEGAL) continue;
        if (sc[c] > 0) keepW++;
        if (sc[c] >= 0) keepD++;
      }
      if (best > 0 && keepW == 1) {
        int own, only;
        analyze_pv(pos, mask, 1, &own, &only, 20);
        if (own >= 2 && own <= 14) {
          int slot = own > 12 ? 12 : own;
          if (capW[slot] < perN * (slot <= 3 ? 1 : 1)) {
            capW[slot]++;
            fprintf(fo, "P w %s %d %d %d %d\n", g.mv, own, only, best, E);
            used = 1;
          }
        }
      } else if (best == 0 && keepD == 1 && E <= 22 && drawCount < capDraw) {
        int own, only;
        analyze_pv(pos, mask, 0, &own, &only, 20);
        drawCount++;
        fprintf(fo, "P d %s %d %d %d %d\n", g.mv, own, only, best, E);
        used = 1;
      }
    }
    if (used) { seen[nseen++ % SEEN_MAX] = ck; fflush(fo); }
  }
  fprintf(stderr, "provate %ld, partenze A/B/C %d/%d/%d, patte %d; per N:", tried, startCount[0], startCount[1], startCount[2], drawCount);
  for (int i = 2; i <= 12; i++) fprintf(stderr, " %d:%d", i, capW[i]);
  fprintf(stderr, "\n");
  fclose(fo);
  return 0;
}
