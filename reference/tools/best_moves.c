// Mossa migliore (la vittoria piu' rapida o la sconfitta piu' lontana) di ogni posizione letta: serve a MakePerfect.cs.
//   cc -O3 -march=native -o best_moves best_moves.c -lpthread
//   ./best_moves posizioni.txt mosse.txt 6     righe «pos mask» -> «indice colonna punteggio». Si puo' interrompere e riprendere.
#define main make_book_main
#include "make_book.c"
#undef main

static int solve_window(u64 pos, u64 mask, int lo, int hi) {
  int E = 42 - popc(mask);
  if (win_cells(pos, mask) & possible_mask(mask)) return (E + 1) / 2;
  int mn = -(E / 2) > lo ? -(E / 2) : lo, mx = (E + 1) / 2 < hi ? (E + 1) / 2 : hi;
  while (mn < mx) {
    int med = mn + (mx - mn) / 2;
    if (med <= 0 && mn / 2 < med) med = mn / 2; else if (med >= 0 && mx / 2 > med) med = mx / 2;
    int r = negamax(pos, mask, 0, med, med + 1);
    if (r <= med) mx = r; else mn = r;
  }
  return mn;
}
static u64 *in_pos, *in_mask; static FILE *out; static int total;
static void *best_work(void *x) {
  for (;;) {
    int i = atomic_fetch_add(&g_next, 1); if (i >= total) return 0;
    if (g_done[i]) continue;
    u64 pos = in_pos[i], mask = in_mask[i], poss = possible_mask(mask), w = win_cells(pos, mask) & poss; int best = -99, at = -1, E = 42 - popc(mask);
    for (int k = 0; k < 7; k++) {
      u64 b = poss & COLM(ORDER[k]); if (!b) continue;
      int v = (w & b) ? (E + 1) / 2 : -solve_window(pos ^ mask, mask | b, -99, at < 0 ? 99 : -best);
      if (at < 0 || v > best) { best = v; at = ORDER[k]; }
    }
    pthread_mutex_lock(&g_mx); fprintf(out, "%d %d %d\n", i, at, best); fflush(out); pthread_mutex_unlock(&g_mx);
  }
}
int main(int argc, char **argv) {
  FILE *f = fopen(argv[1], "r"); int cap = 1 << 20; in_pos = malloc(8 * cap); in_mask = malloc(8 * cap);
  while (fscanf(f, "%llu %llu", (unsigned long long *)&in_pos[total], (unsigned long long *)&in_mask[total]) == 2) total++;
  fclose(f); g_done = calloc(total + 1, 1);
  if ((f = fopen(argv[2], "r"))) { int i, c, v; while (fscanf(f, "%d %d %d", &i, &c, &v) == 3) g_done[i] = 1; fclose(f); }
  out = fopen(argv[2], "a"); tt = calloc(TT_SIZE, sizeof(TE));
  int T = atoi(argv[3]); pthread_t th[16];
  for (int t = 0; t < T; t++) pthread_create(&th[t], 0, best_work, 0);
  for (int t = 0; t < T; t++) pthread_join(th[t], 0);
  fclose(out); return 0;
}
