#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#define TT_LOG 22
#include "../solver/solver.c"
static double now(){struct timespec t;clock_gettime(CLOCK_MONOTONIC,&t);return t.tv_sec+t.tv_nsec*1e-9;}
// posizione casuale con n pedine (gioco random senza vittorie)
static int h[7]; static u64 P[2];
int main(int argc,char**argv){
  int discs=atoi(argv[1]); int N=atoi(argv[2]); srand(5);
  double tot=0,mx=0; int consist=0,bad=0;
  for(int t=0;t<N;t++){
    for(;;){
      memset(h,0,sizeof h); P[0]=P[1]=0; int mv=0, ok=1;
      for(int i=0;i<discs;i++){
        int c; do c=rand()%7; while(h[c]>=6);
        u64 b=1ULL<<(c*7+h[c]); h[c]++;
        u64 mask=P[0]|P[1]; P[mv]|=b; mask|=b;
        if(win_cells(P[mv]&~b,mask&~b)&b){ok=0;break;}
        mv^=1;
      }
      if(ok) break;
    }
    int mv = discs&1; // chi muove: 0 se discs pari
    u64 mask=P[0]|P[1]; u64 pos=P[mv];
    tt_reset(); nodes_clear();
    double t0=now(); scores_pos(pos,mask,0); double dt=now()-t0;
    int best=-99; for(int c=0;c<7;c++) if(out_buf[c]>best) best=out_buf[c];
    tot+=dt; if(dt>mx) mx=dt;
    // coerenza: solve del padre == max dei figli
    tt_reset(); int s=solve_pos(pos,mask,0); if(s!=best) bad++; consist++;
  }
  printf("discs=%d media=%.1f ms max=%.1f ms  coerenza padre=max(figli): %d/%d ok\n",discs,tot/N*1000,mx*1000,consist-bad,consist);
}
