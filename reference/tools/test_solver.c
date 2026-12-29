// Verifica del solutore contro un minimax indipendente (array, nessuna tabella, nessun bitboard).
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "../solver/solver.c"

static int RB[7][6];
static int RH[7];

static int ref_win_at(int c, int r, int pl) {
  static const int dc[4] = {1, 0, 1, 1}, dr[4] = {0, 1, 1, -1};
  for (int d = 0; d < 4; d++) {
    int n = 1;
    for (int s = -1; s <= 1; s += 2) {
      int cc = c + s * dc[d], rr = r + s * dr[d];
      while (cc >= 0 && cc < 7 && rr >= 0 && rr < 6 && RB[cc][rr] == pl) {
        n++;
        cc += s * dc[d];
        rr += s * dr[d];
      }
    }
    if (n >= 4) return 1;
  }
  return 0;
}

static int ref_neg(int mover, int E, int alpha, int beta) {
  if (E == 0) return 0;
  int best = -1000;
  for (int c = 0; c < 7; c++) {
    if (RH[c] >= 6) continue;
    int r = RH[c];
    RB[c][r] = mover;
    RH[c]++;
    int v;
    if (ref_win_at(c, r, mover)) v = (E + 1) / 2;
    else v = (E - 1 == 0) ? 0 : -ref_neg(3 - mover, E - 1, -beta, -alpha);
    RH[c]--;
    RB[c][r] = 0;
    if (v > best) best = v;
    if (best > alpha) alpha = best;
    if (alpha >= beta) break;
  }
  return best;
}

static void to_bits(int mover, u64 *pos, u64 *mask, u64 *neu) {
  *pos = *mask = *neu = 0;
  for (int c = 0; c < 7; c++)
    for (int r = 0; r < 6; r++) {
      u64 b = 1ULL << (c * 7 + r);
      if (RB[c][r]) *mask |= b;
      if (RB[c][r] == mover) *pos |= b;
      if (RB[c][r] == 3) *neu |= b;
    }
}

// Genera una posizione casuale senza vittorie gia' fatte, con E caselle vuote. Ritorna il giocatore di turno.
static int random_position(int targetE, int withNeutral) {
  for (;;) {
    memset(RB, 0, sizeof RB);
    memset(RH, 0, sizeof RH);
    int mover = 1, E = 42, ok = 1, neutralDone = !withNeutral;
    int neutralAt = withNeutral ? 6 + rand() % (42 - targetE - 8 > 1 ? 42 - targetE - 8 : 1) : -1;
    int placed = 0;
    while (E > targetE) {
      if (!neutralDone && placed >= neutralAt) {
        int c;
        do c = rand() % 7; while (RH[c] >= 6);
        RB[c][RH[c]++] = 3;
        E--;
        neutralDone = 1;
        continue;
      }
      int c;
      int tries = 0;
      do c = rand() % 7; while (RH[c] >= 6 && ++tries < 100);
      if (RH[c] >= 6) { ok = 0; break; }
      int r = RH[c];
      RB[c][r] = mover;
      RH[c]++;
      E--;
      placed++;
      if (ref_win_at(c, r, mover)) { ok = 0; break; }
      mover = 3 - mover;
    }
    if (ok && E == targetE) return mover;
  }
}

int main(int argc, char **argv) {
  int N = argc > 1 ? atoi(argv[1]) : 3000;
  srand(argc > 2 ? atoi(argv[2]) : 12345);
  int bad = 0, checked = 0, withNeu = 0;
  for (int t = 0; t < N; t++) {
    int E = 1 + rand() % 14;
    int neu = (t % 3 == 0);
    int mover = random_position(E, neu);
    u64 pos, mask, nu;
    to_bits(mover, &pos, &mask, &nu);
    if (nu) withNeu++;
    tt_reset();
    int a = solve_pos(pos, mask, nu);
    int b = ref_neg(mover, E, -100, 100);
    int o = outcome_pos(pos, mask, nu);
    int ob = b > 0 ? 1 : (b < 0 ? -1 : 0);
    // per-colonna
    scores_pos(pos, mask, nu);
    int sc[7];
    for (int c = 0; c < 7; c++) sc[c] = out_buf[c];
    int colbad = 0;
    int mx = -1000;
    for (int c = 0; c < 7; c++) {
      if (RH[c] >= 6) { if (sc[c] != ILLEGAL) colbad = 1; continue; }
      int r = RH[c];
      RB[c][r] = mover;
      RH[c]++;
      int v;
      if (ref_win_at(c, r, mover)) v = (E + 1) / 2;
      else v = (E - 1 == 0) ? 0 : -ref_neg(3 - mover, E - 1, -100, 100);
      RH[c]--;
      RB[c][r] = 0;
      if (v != sc[c]) colbad = 1;
      if (v > mx) mx = v;
    }
    checked++;
    if (a != b || o != ob || colbad || mx != b) {
      if (bad < 10) printf("DIFF t=%d E=%d neu=%d solver=%d ref=%d outcome=%d/%d colbad=%d max=%d\n", t, E, neu, a, b, o, ob, colbad, mx);
      bad++;
    }
  }
  printf("posizioni controllate: %d (con neutra: %d), differenze: %d\n", checked, withNeu, bad);
  return bad ? 1 : 0;
}
