# DropLooP (nome in codice Catena 4) — note per Claude Code

Gioco mobile (Unity + Firebase opzionale): Forza 4 "da allenamento" con voti alle mosse stile scacchi, orologio, Problemi, Riscatti e la modalita' dropLoop.
Nomi per il giocatore: gioco **DropLooP**, modalita' **dropLoop**. Nel codice restano `Catena4` e `Infinity` (e la chiave dei salvataggi `catena4.save2`: non cambiarla).
Scrivi e rispondi in italiano.

## Regola d'oro
`Assets/Scripts/Core` e' il motore: C# puro, nessun `using UnityEngine`, verificato con i test EditMode. **Non riscriverlo e non duplicarne le regole nel layer Game.**
Se serve cambiare una regola, cambiala in Core e aggiungi/aggiorna il test (Window > General > Test Runner > EditMode > Run All). Tutto deve restare verde.

## Mappa
- `Core/Solver.cs` solutore esatto (bitboard, alfa-beta, tabella di trasposizione). Istanza per thread: ~18 MB ciascuna.
- `Core/State.cs` posizione "dal muro" (Piece.Hum=1 tu, Ai=2, Neu=3 pedina neutra). `Flip()` = Gravita'.
- `Core/Judge.cs` voti esatti (Brillante, Migliore, Buona, Imprecisione, Svista; `Buona` per il giocatore e' «Neutra») e valore delle mosse speciali. Brillante e' molto rara (circa una ogni 70 partite simulate): unica mossa giusta e a prima vista non sembra la migliore (`Hidden`); mai da una stima o da uno strumento.
- `Core/ExactSearch.cs` valore esatto delle mosse con gli eventi gia' annunciati; `ScoresForGrade` calcola solo quanto serve al voto. `Core/OpeningBook.cs` valori esatti delle prime mosse (`Resources/opening_book.bytes`, generato da `reference/tools/make_book.c`).
- `Core/Review.cs` revisione di una mossa (`Reviewer.Analyze`): voto esatto, linea giocata e migliore, perche'. Ogni frase nasce da un fatto controllato (e verificato nei test): non aggiungere spiegazioni che non lo sono. Usa `MatchEngine.History`. `Game/ReviewJob` la calcola in sottofondo (in dropLoop gia' durante la partita); `ReviewScreen` si apre solo quando sono pronte tutte le mosse, prima c'e' il caricamento.
- `Core/SearchAi.cs` ricerca euristica a profondita' limitata che conosce gli eventi in coda.
- `Core/Analyzer.cs` sceglie esatto/euristico (`Judgement.Estimated`), da' i punteggi, vota le mosse (`Rate`), sceglie la mossa dell'IA (`AiMove`).
- `Core/Events.cs` eventi (Gravita', Intruso, Turbo) annunciati 4 mosse prima; `EventFx` e' l'unico posto che li applica.
- `Core/MatchEngine.cs` una partita: `Play(col, special)` ritorna i `Step` da animare. `FromPosition` per Problemi e Riscatti.
- `Core/Retention.cs` catena di mosse (`Combo`), problema del giorno (`Daily`), serie con scudi (`DailyStreak`), rating (`PuzzleRating`), missioni, gemme, strumenti.
- `Core/Progress.cs` `PlayerProgress`: l'unico punto da chiamare per rating, serie, missioni, gemme. `Core/MatchRecord.cs` registra e rigioca una partita.
- `Core/Cosmetics.cs` catalogo del negozio (43 pedine, 12 tavole, 9 cadute): colori, disegno (`Motif`), prezzo oppure obiettivo (`GoalKind`). Tante pedine da comprare quante da sbloccare; gli Id non si cambiano (sono nei salvataggi). I test controllano che ogni pedina si distingua dall'avversario e dai buchi di ogni tavola (sempre chiari). `Core/Feats.cs` vittorie particolari che sbloccano; si contano in `Flows` e si consegnano in `App.Commit`.
- `Game/Motifs.cs` disegni di pedine e tavole come funzioni pure (senza Unity); `Skin` li trasforma in immagini, `Bursts` sono gli effetti di caduta. Negozio in `Pages.Shop`: griglia senza riquadri, il resto nella scheda dell'oggetto con l'anteprima viva.
- `Core/Masters.cs` sfide ai Maestri: dodici personaggi storici (errori dal 30% in giu' di 2,5 punti alla volta) e in fondo il Maestro Ignoto (la Morte, `Perfect`: sempre la mossa esatta, da `Core/PerfectBook.cs` = `Resources/perfect_book.bytes`, generato da `reference/tools/MakePerfect.cs` + `best_moves.c`, poi dal solutore), dal piu' debole al piu' forte (`Error` sempre minore), si aprono uno alla volta; comincia il giocatore, niente orologio, eventi o strumenti (`Flows.MasterAsync`). `MasterVoice` decide quando parlano: solo dopo una loro mossa davvero Migliore o Brillante, al massimo tre volte a partita. Ritratti da `Assets/Art/make_masters.py` in `Resources/Masters` (bocca chiusa e `_talk`), mostrati da `Game/MasterView`. Einstein e' escluso per i diritti d'immagine.
- `Core/Badges.cs` 12 stemmi (obiettivi a lungo termine, danno gemme); si assegnano in `App.Commit`. Simboli in `Icons.Crest`.
- `Core/Progression.cs`, `Scoring.cs`, `Run.cs` curva di difficolta', punti, serie in corso (tutti i numeri di bilanciamento sono li').
- `Core/Loc.cs`, `LocTable.cs` lingue (en, it, es, pt, ja): ogni testo per il giocatore si scrive in inglese come `T("...")` e ha una riga in `LocTable`. Dopo nuovi caratteri giapponesi: `python3 Assets/Art/make_fonts.py`.
- Orologio di dropLoop uguale a ogni livello: 1 minuto e +10 s a mossa (`Progression.StartSeconds`, `MoveSeconds`).
- Serie dropLoop: una sconfitta (o il tempo scaduto) la chiude, si riparte dal livello 1 con 0 punti. Restano solo i due record, livello massimo e punteggio massimo, che sono i dati della classifica (`Pages.RankingAsync`). Niente energia o vite.
- I voti sono esatti se il calcolo sta in `Progression.RateExactNodes`, altrimenti stimati (`RateDepth`/`RateNodeBudget`), uguali a ogni livello; una stima da' un errore solo se ha trovato la sconfitta o la vittoria mancata. Nella revisione il limite e' `ReviewNodes`. La forza dell'avversario viene dalla `Curve`.
- `Backend/` IBackend + OfflineBackend (sempre) + FirebaseBackend (solo con `CATENA_FIREBASE`, definito in `Assets/csc.rsp`; SDK e configurazione sono locali e ignorati da git: non aggiungerli al repo) + SaveStore (un JSON in PlayerPrefs).
- Nickname: obbligatorio alla prima partita (`App.EnsureNickAsync`, all'inizio di ogni flusso), si cambia dal Profilo, non e' unico (in classifica c'e' il codice `Nickname.Tag`). Regole in `Core/Nickname.cs` e, uguali, in `firebase/firestore.rules`.
- **Online e offline.** Si gioca sempre sul salvataggio del telefono: tutte le modalita', il negozio, le missioni e la revisione funzionano senza rete. Hanno bisogno della rete solo classifica e account. Non e' una scelta del giocatore: `IBackend.Online` cambia da solo, `App.Tick` si ricollega e `App.Reconnected` sincronizza; nella Home compare «Offline». Una modalita' nuova deve funzionare offline e passare da `App.Commit`.
- `Backend/CloudSync.cs`: `UserDoc` = documento privato `users/{uid}` (cio' che si perderebbe cambiando telefono; `Of` lo scrive, `Apply` lo rilegge: aggiornarli insieme), scritto dopo ogni `App.Commit` solo se cambiato, in transazione con `rev` e `device`. Se ha scritto un altro telefono dello stesso account il documento resta in `Other` e non si copre niente: la Home lo adotta se qui non c'e' nulla di nuovo, altrimenti sceglie il giocatore (`App.ChooseProgressAsync`). Campi nuovi: aggiornare anche le regole. In batchmode si usa sempre OfflineBackend.
- Accesso con Google facoltativo (Profilo > Account, o «Ho gia' un account» nella scheda del nickname): `Backend/GoogleSignIn.cs` apre la finestra di Android, `FirebaseBackend.SignInAsync` aggiunge Google all'account anonimo (stesso uid) o passa a quello esistente. Email solo in Firebase Authentication, mai in Firestore. Uscita ed eliminazione dell'account riportano il telefono a zero (`SaveStore.Reset`). Su iOS non c'e' ancora.
- `Editor/CloudCheck.cs` prova la sincronizzazione con due telefoni finti (`-executeMethod Catena4.EditorTools.CloudCheck.Run`); `Catena4Shots.RunAccount` prova account e rete nelle schermate, `Catena4Shots.RunErrors` gli errori in Problemi e Riscatti: circa un minuto l'una.
- `Game/` interfaccia uGUI costruita da codice, nessun prefab. `App` (navigazione, servizi), `Flows` (Infinity, Problemi, Riscatti), `MatchScreen` (ciclo della partita),
  `ReviewScreen` (revisione delle mosse, a fine partita e nei problemi), `BoardView` (tavola), `Pages` (Home, Profilo, Impostazioni, elenco, negozio, classifica, regole), `Tutorial` (primo avvio), `Sheet` (schede), `Skin` (cosmetici), `Icons`/`Sfx` (generati da codice), `Lane` (un Analyzer con coda per thread di lavoro).
- `Notifications/Reminders.cs` promemoria locali (asmdef a parte, attivo solo col pacchetto Mobile Notifications). `Editor/Catena4Setup.cs` menu "DropLooP": scena, impostazioni, APK.
- `Editor/Catena4Shots.cs` prova in Play da riga di comando (`-executeMethod Catena4.EditorTools.Catena4Shots.Run`): tocca i pulsanti veri e salva le schermate in `Builds/shots`.
- `Resources/catena_data.json` 1000 problemi, generati da `reference/tools/MakePuzzles.cs` + `pick_puzzles.py` e ricontrollati tutti nei test (`EveryPuzzleIsSound`): una sola prima mossa giusta, mai ovvia a prima vista. La difficolta' viene solo dalla posizione: l'avversario gioca sempre perfetto e non c'e' orologio (nemmeno nei Riscatti).
- `reference/` NON e' compilato da Unity: prototipo web (specifica visiva e di flusso), strumenti che hanno generato i problemi, vecchia UI v1.

## Stile
Minimale, corporate con un accento giapponese: fondo carta, indaco = tu, vermiglio = avversario, voti come timbri (pieno esatto, vuoto stima), onde solo nel blocco dropLoop della Home. Icona: la pedina blu che cade su quella arancio; Home: «Drop/Loop» con le pedine al posto delle o. Entrambi da `Assets/Art/make_logo.py`; in gioco `Game/Logo.cs`.
Poche parole per schermata: un titolo, al massimo un dato, un'azione principale. Le spiegazioni stanno nel tutorial e nelle Regole. Suoni brevi e naturali (pietra, koto, campana, bambu').

## Vincoli tecnici
- `Analyzer`, `Solver`, `SearchAi` NON sono thread-safe e non vanno chiamati dal thread principale per le mosse dell'IA e per i voti nell'apertura (fino a ~300 ms).
  Usa `Task.Run` con un `Analyzer` per ruolo (uno per l'IA, uno per i voti), continua sul thread principale con `await`.
- `MatchEngine.Play` e tutto cio' che tocca `Pending`/`S` vanno chiamati dal thread principale. Per i calcoli usa `Snapshot()` (copia).
- Niente acquisti con soldi veri e niente notifiche che colpevolizzano: le ricompense si guadagnano giocando.
- In dropLoop, durante la partita, si vede il voto solo delle mosse Migliori e Brillanti (`MatchConfig.OnlyBest`); per le altre c'e' solo il suono, il resto sta nella revisione.
- Nei problemi si va sempre avanti e indietro tra le mosse fatte (revisione), ma non si cambiano. Si gioca fino alla fine e si fallisce solo perdendo (`PuzzleRating.StarsOf`: 3 mosse migliori, 2 vittoria piu' lenta, 1 patta dopo un errore); la scheda dice dov'era l'errore. Solo un problema perso va nei Riscatti, dove vale la stessa regola: un errore non chiude, si fallisce solo perdendo.
- Un Riscatto si rigioca fino alla fine: un problema dall'inizio, una partita dalla posizione dell'errore. Si salva solo se il voto NON e' `Estimated` e la posizione e' un finale senza eventi (`Analyzer.IsPlainEndgame`).
- Niente `Span`, `record`, `init`: il codice Core deve restare C# 7 (viene compilato anche con mcs nei controlli fuori da Unity).
- Eventi (Gravita', Intruso, Turbo) casuali. In piu', solo in dropLoop, il giocatore puo' usare gli strumenti del negozio, presi con le gemme: Annulla e Gravita', al massimo uno per tipo a partita (`MatchEngine.Undo`, `CanArm`).
- Nome commerciale: "Forza 4"/"Connect 4" sono marchi registrati, non usarli. DropLooP va verificato prima di pubblicare; l'identificativo dell'app e' `com.ggg.droploop` (dopo la pubblicazione non si cambia).
