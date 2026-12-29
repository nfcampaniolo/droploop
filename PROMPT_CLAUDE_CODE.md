# Prompt per Claude Code — costruire l'interfaccia di Catena 4

Copia tutto quello che segue (dalla riga "Contesto" in giù) nella prima richiesta a Claude Code, con la cartella del progetto Unity aperta.

---

## Contesto

Stai lavorando su **Catena 4**, un gioco mobile (Unity 6.3 LTS, Android prima, iOS poi) che è un Forza 4 da allenamento:
ogni mossa riceve un voto stile scacchi (Brillante, Migliore, Buona, Imprecisione, Svista), si gioca contro l'orologio e l'obiettivo
è stimolare la mente e la competizione. Leggi prima `CLAUDE.md` e `README.md`.

Il **motore è già scritto e verificato** (`Assets/Scripts/Core`, 62 test NUnit verdi, nessuna dipendenza da Unity). Non riscriverlo e non duplicare le sue regole:
la tua parte è l'**interfaccia** (`Assets/Scripts/Game`), il collegamento ai salvataggi/backend e la rifinitura.
In `reference/web-prototype` c'è un prototipo web giocabile (`index.html`, aprilo nel browser): è la **specifica visiva e di flusso** per Problemi, Riscatti,
voti alle mosse, mosse speciali, orologio e schede di risultato. Attenzione: la sua modalità Infinity è la versione vecchia (partenze già avviate);
per Infinity fa fede questo prompt. In `reference/v1-ui` c'è la vecchia UI uGUI (disegno della tavola, animazioni di caduta) da cui puoi riprendere idee e codice.

## Le modalità

### 1. Infinity (serie di partite)
- **Ogni partita parte da scacchiera vuota**, una dopo l'altra, a difficoltà crescente. Parametri per livello: `Progression.Plan(level)` (chi muove per primo, errori dell'IA, profondità, orologio, eventi).
- Orologio: `plan.TotalSeconds` all'inizio, `+plan.Increment` a ogni tua mossa. Scorre solo nel tuo turno, a velocità `engine.ClockSpeed` (2 durante il Turbo). Tempo scaduto = `MatchResult.Timeout`.
- **Eventi casuali annunciati 4 mosse prima** (`EventScheduler.LeadPlies`; sono 4 mosse totali, cioè 2 tue e 2 dell'avversario): *Gravità* (la tavola si ribalta), *Intruso* (cade una pedina neutra, la colonna è già decisa e annunciata), *Turbo* (orologio doppio per 6 mosse).
  Mostra sempre un banner con il conto alla rovescia (`event.Remaining(engine.Ply)`) e, per l'Intruso, evidenzia la colonna interessata. Non esistono eventi nel livello 1.
- **Mosse speciali del giocatore**, una tantum a testa per partita, da annunciare *prima* di giocare: *Gravità* (si ribalta dopo la risposta avversaria) e *Intruso* (cade subito una pedina neutra in una colonna a caso).
  Pulsanti attivi solo se `engine.CanArm(kind)`. Si arma il pulsante, poi si tocca la colonna: `engine.Play(col, kind)`.
- Esito: vittoria = livello superato; patta = si rigioca il livello senza perdere vite; sconfitta o tempo scaduto = -1 vita. Si parte con 3 vite (+ fino a 2 di riserva guadagnate coi Riscatti); +1 vita ogni 5 livelli (max 5). Tutto questo è già in `RunState` (`Finish(...)`).
- Punteggio: `Scoring.ForLevel` (via `RunState.Finish`). Mostra la scheda di fine livello con il dettaglio: punti mossa, precisione, base, bonus tempo, moltiplicatore di serie, totale.
- A fine serie: aggiorna il record (`SaveStore.Best`, `BestLevels`) e `backend.SubmitScoreAsync(run.Score, run.Cleared)`.

### 2. Problemi (1000)
- `Resources.Load<TextAsset>("catena_data")` → `CatenaData.puzzles` (10 livelli da 100). Elenco a griglia per livello con le stelle salvate (`SaveStore.Stars`).
- Un problema è una posizione già avviata (`State.FromMoves(p.m)`, tocca a te). `k=="w"`: «vinci in `n` mosse»; `k=="d"`: «tieni la patta». Una sola mossa conserva l'esito.
- `MatchEngine.FromPosition(state, seed, false)`; orologio fisso `Progression.PuzzleSeconds(p)`, senza incremento; l'avversario gioca sempre la difesa migliore (`plan.Blunder = 0`).
- Una mossa Imprecisione o Svista chiude il problema come fallito: mostra le colonne giuste (quelle con `Judge.Sgn(score) == Judge.Sgn(best)`), salva la posizione come Riscatto, offri «Riprova».
- Risolto: 3 stelle se nessuna mossa è «Buona», altrimenti 2. Scheda con «Prossimo problema».

### 3. Riscatto
- Ogni tua mossa normale giudicata Imprecisione o Svista **con voto esatto** (`!judgement.Estimated`) salva la posizione prima della mossa (`SaveStore.AddRiscatto`). Sono i tuoi errori trasformati in problemi personali.
- Si gioca una sola mossa entro 20 s: Migliore, Brillante o Buona = riscattato (`SaveStore.CompleteRiscatto`, esce dall'elenco); ogni 3 riscattati +1 vita di riserva (max 3). Altrimenti si mostra la mossa giusta e il Riscatto resta.
- Posizione: `State.FromGrid(r.g, r.gg)`, `MatchEngine.FromPosition(state, seed, false)`.

### 4. Ricompense e ritorno quotidiano (retention)
Obiettivo: far tornare il giocatore ogni giorno e far sentire ogni mossa. La logica e' gia' nel Core (`Retention.cs`, `Progress.cs`, `MatchRecord.cs`, tutta con test); tu fai interfaccia, suoni, animazioni e salvataggio (`SaveStore.Data.prog`).
Non scrivere regole nuove nella UI: chiama i metodi di `PlayerProgress` e mostra cio' che ritornano.

- **Problema del giorno**: `Daily.DayNumber(DateTime.Now)` → `Daily.PuzzleIndex(data.puzzles, day)`. Uguale per tutti, piu' difficile con la settimana (livello 3 il lunedi' ... 9 la domenica). Una volta risolto: `prog.DailySolved(day, stars)` (serie, gemme, bonus settimanale) e scheda con **Condividi** (`Daily.ShareText(...)`, share sheet nativo Android/iOS). Se non e' ancora fatto, e' il pulsante piu' grande della Home.
- **Serie giornaliera con scudo**: mostra sempre `prog.Streak.AliveCount(today)` con una fiamma; se manca solo oggi per non perderla, evidenzialo. Gli scudi (max 2) si guadagnano coi Riscatti (`SaveStore.CompleteRiscatto(i, out shield)`): mostra un toast quando ne arriva uno e quando uno scudo salva la serie (`StreakChange.ShieldUsed`).
- **Catena di mosse migliori**: `Combo.Chain(moves)` dopo ogni voto. Contatore visibile accanto alla tavola, **il tono del suono sale a ogni anello** (stesso suono, pitch crescente fino alla catena 10), vibrazione leggera, e la catena si spezza con un suono secco quando arriva una Imprecisione/Svista. Il moltiplicatore sui punti mossa e' gia' in `Scoring`; mostra «+N catena» nella scheda di fine livello (`LevelScore.ComboBonus`, `MaxChain`).
- **Brillante e' raro per costruzione: trattalo come evento**. Animazione piu' ricca, suono dedicato, vibrazione piu' forte, breve rallentamento (0,3 s) dell'ultimo disco.
- **Rating dei problemi**: `prog.PuzzleFinished(puzzle, solved, stars)` ritorna `PuzzleOutcome` (rating e grado prima/dopo). Mostra il numero che sale/scende con animazione e il grado (`PuzzleRating.Rank`). Il pulsante «Prossimo» propone `PuzzleRating.Suggest(...)`: il problema non risolto piu' vicino al livello del giocatore.
- **Chiusura di una serie di Infinity**: `Records.Hint(run.Score, save.Best)`. Se e' record: festa. Se `Records.IsClose(hint)`: «Ti mancavano N punti al record» e il pulsante **Ancora una** (un solo tocco, nuova serie subito, nessuna schermata in mezzo). Altrimenti mostra comunque il pulsante.
- **Missioni giornaliere**: `prog.BeginDay(day)` all'avvio e al rientro in primo piano; in Home le 3 missioni con barra di avanzamento (`MissionBoard.Text/TargetOf`, `Progress`). Chiama `prog.MatchFinished(moves, result, usedGravity)` a fine partita di Infinity, `prog.LevelCleared(level)` a ogni livello superato (gemme ogni 5), `prog.ClaimMissions()` al tocco di «Ritira».
- **Gemme e cosmetici**: `prog.Gems`; negozio con `Cosmetics.All` (pedine, tavole, effetti di caduta), `prog.Buy(id)`, `prog.Equip(id)`. Si comprano solo con gemme guadagnate: **nessun acquisto con soldi veri per ora**. La tavola e le pedine devono leggere `prog.Disc/Board/Fx`. Parti con una sola variante in piu' per tipo e aggiungi il resto dopo.
- **Partita registrata**: durante una partita di Infinity riempi un `MatchRecord` (`Level`, `Seed`, `HumanFirst`, `Add(col, special)` per ogni mossa di entrambi). `Replay` la rigioca identica. Salva in `SaveStore.Data.lastRecord` (JSON) quella del record. Servira' per «Sfida il tuo record» (fantasma) e per l'analisi finale; per ora salvala soltanto.
- **Notifiche locali** (pacchetto Unity Mobile Notifications): al massimo una al giorno, all'ora scelta dal giocatore (default 19:00), solo se oggi non ha ancora fatto il problema del giorno; testi utili e neutri («Il problema di oggi e' pronto», «Hai 3 Riscatti da fare»). Mai messaggi che colpevolizzano per la serie persa. Chiedi il permesso al momento giusto (dopo il primo problema risolto), non all'avvio.
- **Analytics** (Firebase, solo se abilitato): `app_open`, `daily_started`, `daily_solved` (stelle, serie), `puzzle_end` (livello, esito), `infinity_end` (livelli, punteggio, durata), `riscatto_solved`, `mission_claimed`, `shield_used`, `cosmetic_bought`, `share_tapped`. Servono per leggere ritorno al giorno 1, 7 e 30 e la lunghezza delle sessioni.

## Il ciclo di una partita (Infinity)

```
engine = new MatchEngine(Progression.Plan(run.Level), seed);
analyzerAi = new Analyzer();  analyzerRate = new Analyzer();   // due istanze, mai condivise tra thread
loop finche' !engine.Over:
  se engine.Turn == Piece.Hum:
      attendi la scelta (colonna + eventuale special armata) o il timeout dell'orologio
      before = engine.Snapshot();                                  // PRIMA di giocare
      report = engine.Play(col, special);                          // thread principale
      lancia   ratingTask = Task.Run(() => analyzerRate.Rate(before, col, special, plan.Depth, plan.NodeBudget));
      se !engine.Over: lancia aiTask = Task.Run(() => MatchEngine.ChooseAiMove(analyzerAi, engine.Snapshot(), plan, new System.Random(seed2)));
      anima report.Steps (Drop, Intruder, Flip, Announce, Turbo, End) mentre i task girano
      judgement = await ratingTask  -> mostra il badge (✦ ★ ✓ ?! ??), aggiungi alla lista mosse, se Imprecisione/Svista e !Estimated: AddRiscatto
  altrimenti (turno IA):
      col = await aiTask  (pausa minima ~600 ms per leggibilita')
      report = engine.Play(col, SpecialKind.None);  anima i passi
fine: engine.Result, secondi residui, run.Finish(moves, result, secondsLeft)
```

Dettagli che contano:
- `Step.Kind`: `Drop` (col,row,Piece), `Intruder` (pedina neutra: col,row), `Flip` (ribalta la tavola con animazione, poi `S.G` cambia verso), `Announce` (nuovo evento in coda: banner), `Turbo` (inizia il Turbo), `End` (risultato + `Cells` da evidenziare; per la patta da doppia linea sono entrambe).
- Righe e colonne dello stato sono "dal muro": per disegnare, se `S.G == 1` la riga 0 sta in alto. Il ribaltamento anima ogni colonna che si inverte.
- Un voto con `Estimated == true` viene dalla ricerca euristica (apertura o evento pendente): mostralo con un segno di stima (es. contorno tratteggiato o «~») e non assegnare Brillante/penalità pesanti oltre a quelle già decise dal Core.
- Voti: ✦ Brillante (ciano), ★ Migliore (menta), ✓ Buona (verde chiaro), ?! Imprecisione (ambra), ?? Svista (rosso). Punti e pesi sono in `Scoring`.
- Mentre l'IA pensa mostra «L'avversario pensa…». Se l'orologio del giocatore scade durante il calcolo di un voto, il voto viene comunque mostrato.
- Rotazione schermo: solo verticale.

## Interfaccia
Stile del prototipo web: sfondo scuro, accenti menta (tu), rosa (avversario), grigio (pedina neutra), ambra (evidenze). `UiKit` ha già i colori, i pannelli arrotondati, etichette e pulsanti.
Schermate: Home (Problema del giorno in evidenza con serie e scudi, 3 missioni, Infinity, Problemi con rating e grado, Riscatto con contatore, Negozio, Regole, record e vite di riserva) · Partita (barra con livello/punteggio/vite, orologio, banner eventi, tavola, striscia dei voti, pulsanti Gravità e Intruso) · Elenco problemi · Schede di fine partita/problema/livello · Regole (testo breve con tutto quello sopra).
Ogni tocco deve rispondere subito: i calcoli sono sempre fuori dal thread principale.

## Come lavorare
1. **M0**: apri il progetto, importa `Assets`, esegui i test EditMode (tutti verdi), premi Play sulla scena con `Catena4Bootstrap` (deve mostrare i problemi caricati e i tempi di solutore e IA). Riporta i tempi.
2. **M1**: `BoardView` (riprendi `reference/v1-ui/BoardView.cs` adattandolo a `State`, pedina neutra, ribaltamento) + schermata di prova con una partita contro l'IA.
3. **M2**: Problemi (è la modalità più semplice: tutto esatto, nessun evento).
4. **M3**: Infinity completo con eventi, mosse speciali, orologio, vite e schede.
5. **M4**: Riscatto e vite di riserva.
6. **M5 — ritorno quotidiano**: Problema del giorno + condivisione, serie con scudi, rating e grado dei problemi, schermata «Ancora una» a fine serie.
7. **M6 — sensazione di gioco**: catena con suono a tono crescente, vibrazione, animazione dei Brillanti, contatore, scheda di fine livello con bonus catena.
8. **M7 — meta-progressione**: missioni giornaliere, gemme, negozio cosmetici, notifiche locali, analytics.
9. **M8**: rifinitura (suoni, animazioni, schermata Regole). **M9** (solo se te lo chiedo): Firebase, vedi `README.md`; poi sfida al fantasma, analisi di fine partita, lega settimanale.
Fai un commit per milestone. Dopo ogni milestone: test EditMode verdi, build Android avviabile, e dimmi cosa hai verificato davvero e cosa no.

## Regole per te
- Non modificare `Core` senza motivo; se lo fai, aggiorna i test e spiega perché.
- Nessuna logica di gioco nella UI: chiedi sempre al `MatchEngine`.
- Se qualcosa nel Core ti sembra sbagliato, scrivi un test che lo dimostra prima di toccarlo.
- Non inventare numeri di bilanciamento: sono in `Progression`/`Scoring`. Se il gioco è troppo facile o difficile, dimmelo con i dati (partite giocate, esiti) invece di cambiarli a occhio.
- Misura la durata delle mosse dell'IA su un telefono vero e riportala: se supera ~700 ms nell'apertura, abbassa `NodeBudget` in `Progression` e dimmelo.
