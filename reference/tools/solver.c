// Solutore esatto di Forza 4 (7x6) a bitboard, con una pedina neutra opzionale.
//
// Rappresentazione (come nel solutore di Pascal Pons): colonna c occupa i bit c*7 .. c*7+5,
// il bit c*7+6 e' una sentinella sempre a zero. Riga 0 = fondo.
//   pos  = pedine di chi deve muovere
//   mask = tutte le caselle occupate (anche la neutra)
//   neu  = pedina neutra (al massimo una; non appartiene a nessuno)
//
// Punteggio per chi muove: > 0 vince, 0 patta, < 0 perde.
// Una vittoria con E caselle vuote prima della mossa vincente vale (E+1)/2;
// una sconfitta, simmetricamente, vale -((E'+1)/2) con E' = caselle vuote prima della mossa avversaria.
// Piu' e' vicino alla fine, piu' e' piccolo: vincere presto vale di piu', perdere tardi vale di piu'.

#include <stdint.h>

typedef uint64_t u64;
typedef int8_t i8;

#ifndef TT_LOG
#define TT_LOG 21
#endif
#define TT_SIZE (1u << TT_LOG)

#define BOTTOM (1ULL | (1ULL << 7) | (1ULL << 14) | (1ULL << 21) | (1ULL << 28) | (1ULL << 35) | (1ULL << 42))
#define BOARD (BOTTOM * 63ULL)
#define COLM(c) (63ULL << ((c) * 7))
#define ILLEGAL (-99)

static u64 tt_key[TT_SIZE];
static i8 tt_lo[TT_SIZE], tt_hi[TT_SIZE];
static unsigned long long nodes_cnt;
static int out_buf[8];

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
  nodes_cnt++;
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
  if (tt_key[ix] == key) {
    if (tt_lo[ix] > lo) lo = tt_lo[ix];
    if (tt_hi[ix] < hi) hi = tt_hi[ix];
  }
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
  tt_key[ix] = key;
  tt_lo[ix] = (i8)lo;
  tt_hi[ix] = (i8)hi;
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

// Solo l'esito: -1 perde, 0 patta, 1 vince (molto piu' veloce del punteggio esatto).
int outcome_pos(u64 pos, u64 mask, u64 neu) {
  int nb = popc(mask), E = 42 - nb;
  if (win_cells(pos, mask) & possible_mask(mask)) return 1;
  if (E <= 0) return 0;
  int r = negamax(pos, mask, neu, -1, 1);
  return r >= 1 ? 1 : (r <= -1 ? -1 : 0);
}

static u64 play_child(u64 pos, u64 mask, u64 neu, u64 m, u64 *cmask) {
  *cmask = mask | m;
  return (pos ^ mask) & ~neu;
}

// Punteggio esatto di ogni colonna per chi muove (ILLEGAL se piena). Risultato in out_buf[0..6].
void scores_pos(u64 pos, u64 mask, u64 neu) {
  int E = 42 - popc(mask);
  u64 poss = possible_mask(mask);
  u64 wc = win_cells(pos, mask) & poss;
  for (int c = 0; c < 7; c++) {
    u64 m = poss & COLM(c);
    if (!m) {
      out_buf[c] = ILLEGAL;
    } else if (wc & m) {
      out_buf[c] = (E + 1) / 2;
    } else {
      u64 cm;
      u64 cp = play_child(pos, mask, neu, m, &cm);
      out_buf[c] = -solve_pos(cp, cm, neu);
    }
  }
}

// Come scores_pos ma solo esiti (-1/0/1).
void outcomes_pos(u64 pos, u64 mask, u64 neu) {
  u64 poss = possible_mask(mask);
  u64 wc = win_cells(pos, mask) & poss;
  for (int c = 0; c < 7; c++) {
    u64 m = poss & COLM(c);
    if (!m) {
      out_buf[c] = ILLEGAL;
    } else if (wc & m) {
      out_buf[c] = 1;
    } else {
      u64 cm;
      u64 cp = play_child(pos, mask, neu, m, &cm);
      out_buf[c] = -outcome_pos(cp, cm, neu);
    }
  }
}

int *out_ptr(void) { return out_buf; }
unsigned long long nodes_get(void) { return nodes_cnt; }
void nodes_clear(void) { nodes_cnt = 0; }
void tt_reset(void) {
  for (unsigned i = 0; i < TT_SIZE; i++) tt_key[i] = 0;
}
