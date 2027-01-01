# DropLooP (nome in codice Catena 4) — motore verificato + prompt per costruire l'interfaccia in Unity

Forza 4 da allenamento: ogni mossa ha un voto come negli scacchi, si gioca contro l'orologio, c'e' una serie infinita di problemi,
una sezione Riscatto fatta dei tuoi stessi errori e la modalita' **dropLoop** (nel codice: Infinity): partite una dopo l'altra, sempre da scacchiera vuota,
a difficolta' crescente, con eventi casuali annunciati 4 mosse prima.

## Cosa c'e' (e cosa no)

| Parte | Stato |
|---|---|
| `Assets/Scripts/Core` — motore (solutore esatto, voti, IA, eventi, partita, punteggi, serie) | **Scritto e provato**: test compilati ed eseguiti con Mono fuori da Unity |
| `Assets/Resources/catena_data.json` — 1000 problemi | **Verificati uno per uno** con il solutore C# (mossa unica, vittoria in n, patta) |
| `Assets/Scripts/Backend` — salvataggi, backend offline, Firebase | Offline e salvataggi compilano; **Firebase non e' provato** (serve l'SDK) |
| `Assets/Scripts/Game` — interfaccia | **Scritta** (Infinity, Problemi, Riscatti, giorno, missioni, negozio). Provata in Play su Unity 6000.3.31f1 (Home, Regole, inizio di Infinity) e per intero in un simulatore; APK creato, installata e avviata su un Pixel 10a (Android 17) |
| `reference/` — prototipo web, strumenti di generazione, vecchia UI | Non compilato da Unity; serve da specifica |

Aperto e compilato con Unity 6000.3.31f1: test verdi nell'editor, build Android riuscita. iOS e Firebase non sono mai stati compilati.

## Le regole di dropLoop

- Ogni partita parte da **scacchiera vuota**. Livelli crescenti: l'IA sbaglia sempre meno (72% al livello 1, 52% al 5, 24% al 12, 13% al 50, 7% al 100, 0% dal 150), cerca piu' in profondita', l'orologio si stringe, gli eventi sono piu' frequenti. Dal livello 10 la apre l'IA una partita ogni cinque, poi piu' spesso.
- **Voto alle mosse**: Brillante, Migliore, Buona, Imprecisione, Svista. Vengono dal solutore esatto quando e' davvero esatto: da 14 pedine in poi e senza eventi pendenti. Nell'apertura sono una **stima** (`Judgement.Estimated`), perche' dalla scacchiera vuota il solutore esatto impiega secondi.
- **Eventi** (dal livello 2), annunciati `EventScheduler.LeadPlies = 4` mosse prima — intese come mosse totali, 2 tue e 2 dell'avversario; se le volevi tutte tue, porta il valore a 8:
  *Gravita'* (la tavola si ribalta; se il ribaltamento crea linee a entrambi e' patta), *Intruso* (cade una pedina neutra: la colonna e' decisa e annunciata subito, cosi' il voto resta esatto), *Turbo* (orologio doppio per 6 mosse; l'ho aggiunto io, si toglie mettendo a 0 il suo peso in `EventScheduler.TryAnnounce`). Mai negli ultimi ~14 turni: il finale resta esatto.
- **Strumenti** (solo dropLoop, uno per tipo a partita, comprati con le gemme del gioco): *Annulla* riprende l'ultima mossa, anche subito dopo una sconfitta; *Gravita'* ribalta la tavola dopo la tua mossa e la risposta.
- **Stemmi**: 12 obiettivi a lungo termine con premio in gemme (`Core/Badges.cs`).
- Esito: vittoria = livello superato; patta = si rigioca il livello, senza punti; sconfitta o tempo scaduto = fine della serie: si riparte dal livello 1 con 0 punti. Niente energia ne' attese.
- Restano solo due record, livello massimo e punteggio massimo: sono i due dati della classifica. Senza Firebase la classifica mostra solo i propri.
- Gioca con un amico (solo online): si crea una sfida e si passa il codice. Gravita' e Intruso a scelta, partita singola o al meglio di 3 o 5, 1 minuto a testa e +10 s a mossa, rivincita. Chi abbandona o resta offline 30 secondi perde.
- Riscatti, dentro i Problemi: si rigiocano fino alla fine (un problema dall'inizio, una partita dalla posizione dell'errore). Ogni 3 risolti +5 gemme, ogni 4 uno scudo.
- Punti: 40 / 20 / 10 / 0 / -25 per voto di mossa (mai sotto zero in totale), base 100 x livello, 1 punto per secondo avanzato, tutto moltiplicato per la serie (1 + 0,25 x vittorie di fila, massimo 3).
- **Catena**: ogni Migliore/Brillante allunga la catena, Buona la tiene, Imprecisione/Svista la spezzano. I punti positivi di una mossa valgono +10% per anello (massimo +100%). La Svista non e' mai moltiplicata.

## Ritorno quotidiano e ricompense

Nel Core (testati) c'e' tutto il necessario per far tornare il giocatore, senza trucchi scorretti:
- **Percorso dei Problemi**: 1000 problemi in ordine, uno per volta: ognuno si apre solo superando il precedente (quelli fatti si rigiocano per le stelle; al rating conta solo il primo tentativo). Sette pagine colorate: legno, pietra, bronzo (100 problemi l'una), argento, oro, platino (200), diamante (100). A ogni problema superato la pedina avanza sul sentiero a tutto schermo (`Game/PathView.cs`); ogni 10 una tappa da 10 gemme. Il problema del giorno e' separato e non apre niente.
- **Problema del giorno**: uguale per tutti, difficolta' crescente da lunedi' (livello 3) a domenica (9), testo da condividere senza spoiler (quadratini colorati dei voti).
- **Serie giornaliera con scudi**: un giorno saltato la spezza, salvo scudo (max 2, se ne guadagna uno ogni 4 Riscatti risolti). +20 gemme ogni 7 giorni.
- **Rating dei problemi** stile Elo (parte da 800) con 7 gradi, da Novizio a Oracolo.
- **Missioni giornaliere** (3 su 6 tipi), **gemme** e **negozio cosmetici** (pedine, tavole, effetti): si comprano solo con gemme guadagnate giocando.
- **Fine serie**: «Ti mancavano N punti al record» + «Ancora una».
- **Partita registrata** (`MatchRecord`): rigioca identica ogni partita; base per sfida al fantasma e analisi di fine partita (non ancora in interfaccia).
- Nel prompt: suono a tono crescente sulla catena, vibrazione, notifiche locali al massimo una al giorno, analytics per leggere ritorno a 1, 7 e 30 giorni.
Gli effetti sul ritorno non sono garantiti: vanno misurati con le analytics, non assunti.

## Controlli fatti

- Solutore C# = solutore C nativo su 80 posizioni; = minimax lento indipendente su 250 posizioni (un terzo con pedina neutra).
- Ricerca euristica a profondita' piena = solutore esatto; con Gravita' e Intruso in coda = riferimento lento che applica gli eventi.
- Valore di Gravita' e Intruso, risposta a una Gravita' annunciata, esito della partita rispetto alla tavola, eventi che scattano esattamente 4 mosse dopo l'annuncio, mai due pedine neutre, finali coerenti su 400 partite simulate.
- Problemi giocati con le mosse migliori contro un avversario perfetto: vincono in esattamente n mosse.
- Livelli: crescita logaritmica (tabella `Curve` in `Progression.cs`). Con 60 partite simulate per livello: al 5 arriva oltre il 90% delle serie, al 12 il 60-85%, al 25 il 6-65%, al 50 da quasi zero al 33%, al 100 meno di una su 2.000 anche per i piu' forti. Sono giocatori simulati, senza strumenti: i numeri vanno confrontati con partite vere.
- Velocita' (Mono su server, non un telefono): mossa dell'IA ~21 ms in media, massimo ~300 ms; problema piu' lento risolto in 153 ms. Su un Pixel 10a (build di sviluppo, `Game/Bench.cs`, 4 partite per livello): IA massimo 56 ms, voti massimo 128 ms, livelli da 1 a 15. `NodeBudget` va bene cosi'; da rimisurare su un telefono economico (soglia ~700 ms).

## Lingue

Il gioco e' in inglese; in Impostazioni si sceglie italiano, spagnolo, portoghese o giapponese. Il testo inglese nel codice e' la chiave (`T("Play")`), le traduzioni sono in `Core/LocTable.cs`, un test controlla che non ne manchi nessuna. Le traduzioni vanno rilette da madrelingua prima di pubblicare, soprattutto il giapponese.

## Da sapere

- Il prototipo web in `reference/web-prototype` ha ancora Infinity "a partenze avviate": per Infinity fa fede questo README e il prompt.
- Due `Analyzer` (uno per l'IA, uno per i voti) occupano ~18 MB ciascuno di tabella di trasposizione.
- I numeri di bilanciamento sono tutti in `Progression.cs` e `Scoring.cs`. La classifica Firestore ha solo un filtro di plausibilita' (`firebase/firestore.rules`), non un anti-cheat.
- "Forza 4" e "Connect 4" sono marchi registrati: non usarli. Il nome scelto e' DropLooP: prima di pubblicare va controllato che sia libero.

## Provarlo (senza Firebase)

1. Unity Hub: installa Unity 6.3 LTS con il modulo Android, poi Add > questa cartella (`Packages` e `ProjectSettings` ci sono gia').
2. Menu **DropLooP > Prepara il progetto** (crea la scena e imposta Portrait), poi Play.
3. Test: Window > General > Test Runner > EditMode > Run All (74 verdi: 72 del Core, 2 dei promemoria).
4. Menu **DropLooP > Build Android**: crea `Builds/droploop.apk`. I tempi dell'IA sul telefono si misurano con `Game/Bench.cs`.

## Firebase

Progetto `droploop-ggg`, app Android `com.ggg.droploop`: Auth anonima e Google (facoltativo), Firestore `scores/{uid}` per la classifica (pubblica) e `users/{uid}` per i dati del giocatore (privati), Analytics.
SDK e configurazione **non sono nel repo** (290 MB e file del progetto, vedi `.gitignore`): senza, il gioco compila lo stesso e resta offline. Per attivarlo su un computer nuovo:

1. Firebase Unity SDK 14.3.0: importa i pacchetti Auth, Firestore, Database, Analytics e RemoteConfig.
2. Metti `google-services.json` (console Firebase > Impostazioni progetto) in `Assets/`.
3. Crea `Assets/csc.rsp` con la riga `-define:CATENA_FIREBASE` (non usare Player Settings: finirebbe nel repo e senza SDK non compilerebbe).
4. **DropLooP > Build Android** scarica da solo le librerie Android.

Regole della classifica: `cd firebase && firebase deploy --only firestore:rules --project droploop-ggg`. Regole delle sfide con un amico (Realtime Database): lo stesso con `--only database`.
Senza rete il gioco funziona per intero, tranne classifica e account; si ricollega e sincronizza da solo quando la rete torna.
Accesso con Google: il provider va attivato in Authentication e `google-services.json` riscaricato dopo; ogni firma dell'app (debug, Google Play) deve avere la sua impronta SHA-1 nel progetto Firebase.
Remote Config non e' collegato al bilanciamento: per ora i numeri stanno nel codice.

## Strumenti (`reference/tools`)
`solver.c` (solutore, anche WebAssembly), `gen.c` + `build_data.js` (generano e verificano problemi), `test_solver.c`, `test_engine.js`, `bench.c`.
