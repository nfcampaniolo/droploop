// Genera il libro delle aperture (Assets/Resources/opening_book.bytes): il punteggio esatto di ogni posizione con PLY pedine.
// Primo byte: PLY. Poi un valore (i8) per posizione, nell'ordine in cui OpeningBook.cs le ricostruisce: chiave canonica (minimo tra la
// posizione e la sua immagine allo specchio) crescente, senza le partite gia' finite. Le posizioni con meno pedine si ricavano da queste.
// Stesso solutore di solver.c, con la tabella condivisa tra i thread (512 MB, senza lock: chiave in xor col valore).
//   cc -O3 -o make_book make_book.c -lpthread
//   ./make_book                                       quante sono
//   ./make_book Assets/Resources/opening_book.bytes 6   calcola con 6 thread (decine di minuti)
#include <pthread.h>
#include <stdatomic.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define PLY 5
#define TT_LOG 25


typedef uint64_t u64;
typedef int8_t i8;

#define TT_SIZE (1u << TT_LOG)

#define BOTTOM (1ULL | (1ULL << 7) | (1ULL << 14) | (1ULL << 21) | (1ULL << 28) | (1ULL << 35) | (1ULL << 42))
#define BOARD (BOTTOM * 63ULL)
#define COLM(c) (63ULL << ((c) * 7))

typedef struct { u64 k, v; } TE;
static TE *tt;

static const int ORDER[7] = {3, 2, 4, 1, 5, 0, 6};

static inline int popc(u64 x) { return __builtin_popcountll(x); }
static inline u64 possible_mask(u64 mask) { return (mask + BOTTOM) & BOARD; }

// Caselle vuote che completerebbero un quattro per il giocatore con le pedine p.
static u64 win_cells(u64 p, u64 mask) {
  u64 r = (p << 1) & (p << 2) & (p << 3);
  u64 q = (p << 7) & (p << 14);
  r |= q & (p << 21);
  r |= q & (p >> 7);
  q = (p >> 7) & (p >> 14);
  r |= q & (p << 7);
  r |= q & (p >> 21);
  q = (p << 6) & (p << 12);
  r |= q & (p << 18);
  r |= q & (p >> 6);
  q = (p >> 6) & (p >> 12);
  r |= q & (p << 6);
  r |= q & (p >> 18);
  q = (p << 8) & (p << 16);
  r |= q & (p << 24);
  r |= q & (p >> 8);
  q = (p >> 8) & (p >> 16);
  r |= q & (p << 8);
  r |= q & (p >> 24);
  return r & (BOARD ^ mask);
}

static inline u64 make_key(u64 pos, u64 mask, u64 neu) {
  u64 k = pos + mask;
  if (neu) k |= (u64)(__builtin_ctzll(neu) + 1) << 49;
  return k | (1ULL << 63);
}
static inline unsigned idx_of(u64 key) { return (unsigned)((key * 0x9E3779B97F4A7C15ULL) >> (64 - TT_LOG)); }

static int negamax(u64 pos, u64 mask, u64 neu, int alpha, int beta) {
  int nb = popc(mask), E = 42 - nb;
  u64 poss = possible_mask(mask);
  u64 opp = (pos ^ mask) & ~neu;
  u64 ow = win_cells(opp, mask);
  u64 forced = poss & ow;
  if (forced) {
    if (forced & (forced - 1)) return -(E / 2);
    poss = forced;
  }
  u64 next = poss & ~(ow >> 1);
  if (!next) return -(E / 2);
  if (nb >= 40) return 0;

  int lo = -((E - 2) / 2), hi = (E - 1) / 2;
  u64 key = make_key(pos, mask, neu);
  unsigned ix = idx_of(key);
  { u64 v = __atomic_load_n(&tt[ix].v, __ATOMIC_RELAXED), k = __atomic_load_n(&tt[ix].k, __ATOMIC_RELAXED);
    if ((k ^ v) == key) { int l = (i8)(v & 255), h = (i8)((v >> 8) & 255); if (l > lo) lo = l; if (h < hi) hi = h; } }
  if (lo >= hi) return lo;
  if (lo >= beta) return lo;
  if (hi <= alpha) return hi;
  if (alpha < lo) alpha = lo;
  if (beta > hi) beta = hi;

  u64 mv[7];
  int sc[7], n = 0;
  for (int i = 0; i < 7; i++) {
    u64 m = next & COLM(ORDER[i]);
    if (!m) continue;
    int s = popc(win_cells(pos | m, mask | m));
    int j = n++;
    while (j > 0 && sc[j - 1] < s) {
      sc[j] = sc[j - 1];
      mv[j] = mv[j - 1];
      j--;
    }
    sc[j] = s;
    mv[j] = m;
  }

  u64 npos = (pos ^ mask) & ~neu;
  int a0 = alpha, best = -1000;
  for (int i = 0; i < n; i++) {
    int s = -negamax(npos, mask | mv[i], neu, -beta, -alpha);
    if (s > best) best = s;
    if (best > alpha) alpha = best;
    if (alpha >= beta) break;
  }

  if (best <= a0) {
    if (best < hi) hi = best;
  } else if (best >= beta) {
    if (best > lo) lo = best;
  } else {
    lo = hi = best;
  }
  { u64 v = (u64)(uint8_t)(i8)lo | (u64)(uint8_t)(i8)hi << 8 | 1ULL << 63; __atomic_store_n(&tt[ix].v, v, __ATOMIC_RELAXED); __atomic_store_n(&tt[ix].k, key ^ v, __ATOMIC_RELAXED); }
  return best;
}

int solve_pos(u64 pos, u64 mask, u64 neu) {
  int nb = popc(mask), E = 42 - nb;
  if (win_cells(pos, mask) & possible_mask(mask)) return (E + 1) / 2;
  int mn = -(E / 2), mx = (E + 1) / 2;
  while (mn < mx) {
    int med = mn + (mx - mn) / 2;
    if (med <= 0 && mn / 2 < med) med = mn / 2;
    else if (med >= 0 && mx / 2 > med) med = mx / 2;
    int r = negamax(pos, mask, neu, med, med + 1);
    if (r <= med) mx = r;
    else mn = r;
  }
  return mn;
}

typedef struct { u64 key, pos, mask; } P;
static u64 mirror(u64 b) { u64 r = 0; for (int c = 0; c < 7; c++) r |= ((b >> (c * 7)) & 127ULL) << ((6 - c) * 7); return r; }
static int cmp(const void *a, const void *b) { u64 x = ((const P *)a)->key, y = ((const P *)b)->key; return x < y ? -1 : x > y; }
static P *g_cur; static i8 *g_out; static int g_to; static atomic_int g_next;
static FILE *g_part; static char *g_done; static pthread_mutex_t g_mx = PTHREAD_MUTEX_INITIALIZER;
static void *work(void *x) {
  for (;;) {
    int i = atomic_fetch_add(&g_next, 1); if (i >= g_to) return 0;
    if (g_done[i]) continue;
    g_out[i] = (i8)solve_pos(g_cur[i].pos, g_cur[i].mask, 0);
    pthread_mutex_lock(&g_mx); fwrite(&i, 4, 1, g_part); fputc(g_out[i], g_part); fflush(g_part); pthread_mutex_unlock(&g_mx);
  }
}
int main(int argc, char **argv) {
  P *cur = malloc(sizeof(P)); int n = 1; cur[0] = (P){0, 0, 0};
  for (int ply = 0; ply < PLY; ply++) {
    P *nx = malloc(sizeof(P) * (size_t)n * 7); int m = 0;
    for (int i = 0; i < n; i++) {
      u64 poss = possible_mask(cur[i].mask), wc = win_cells(cur[i].pos, cur[i].mask) & poss;
      for (int c = 0; c < 7; c++) {
        u64 b = poss & COLM(c); if (!b || (wc & b)) continue;
        u64 pos = cur[i].pos ^ cur[i].mask, mask = cur[i].mask | b, mp = mirror(pos), mm = mirror(mask);
        P q = {pos + mask, pos, mask}; if (mp + mm < q.key) q = (P){mp + mm, mp, mm};
        nx[m++] = q;
      }
    }
    qsort(nx, m, sizeof(P), cmp);
    int k = 0; for (int i = 0; i < m; i++) if (!k || nx[i].key != nx[k - 1].key) nx[k++] = nx[i];
    free(cur); cur = nx; n = k;
  }
  if (argc < 3) { printf("%d\n", n); return 0; }
  g_cur = cur; g_to = n; g_out = malloc(n); tt = calloc(TT_SIZE, sizeof(TE));
  // si puo' interrompere e riprendere: i valori gia' calcolati stanno in <file>.part (indice, valore)
  char part[1024]; snprintf(part, sizeof part, "%s.part", argv[1]); g_done = calloc(n, 1);
  FILE *p = fopen(part, "rb"); int k; if (p) { while (fread(&k, 4, 1, p) == 1) { int v = fgetc(p); if (v == EOF) break; g_out[k] = (i8)v; g_done[k] = 1; } fclose(p); }
  g_part = fopen(part, "ab");
  int T = atoi(argv[2]); if (T < 1) T = 1; if (T > 16) T = 16;
  pthread_t th[16];
  for (int t = 0; t < T; t++) pthread_create(&th[t], 0, work, 0);
  for (int t = 0; t < T; t++) pthread_join(th[t], 0);
  FILE *f = fopen(argv[1], "wb"); fputc(PLY, f); fwrite(g_out, 1, n, f); fclose(f); fclose(g_part); remove(part);
  return 0;
}
