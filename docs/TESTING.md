# Prove a mano

I test automatici (`dotnet test tests/C0n50le.Tests`) coprono la logica. Queste prove servono per quello che dipende da
Windows, dal controller e dallo schermo. Per avere una libreria di prova: `tools/TestGames/Make-TestLibrary.ps1`, poi
Sistema → Libreria → Cartella giochi → `tools/TestGames/library`.

## Esito della 0.1.0 (26/11/2026, Windows 11, schermo 4096×2160 al 300%, controller Xbox via Bluetooth)

| Prova | Esito |
|---|---|
| Avvio a schermo intero, intro, tour alla prima apertura | ok |
| Scansione della cartella con i 4 giochi di prova | ok |
| Copertine automatiche (Control Resonant, Pokémon Pokopia) e "Cerca un altro titolo" (EA Sports FC 27, Grand Theft Auto VI) | ok |
| Navigazione con frecce, Invio, Esc, tasto Applicazioni, F1 | ok |
| Avvio di un gioco, ritorno con Ctrl+Alt+F11, "Riprendi" senza seconda istanza, ritorno automatico alla chiusura | ok |
| Il gioco appena chiuso passa in testa alla fila | ok |
| Popup delle opzioni sulla card, Sistema e tutte le categorie, selettori, dialoghi | ok |
| I cinque temi su home e Sistema | ok |
| Controller rilevato in Sistema → Comandi ("Xbox") | ok |
| Pacchetto: setup e portatile | vedi la release |

## Da provare con il controller in mano

- [ ] Toccare il pad: la pill passa a "Xbox", compaiono i suggerimenti in basso, sparisce il puntatore, le card hanno il bordo.
- [ ] Muovere il mouse: tornano il puntatore e il "⋯" sulla card selezionata, spariscono i suggerimenti.
- [ ] Croce e stick: spostamento, ripetizione tenendo premuto. A avvia, Y apre le opzioni, B chiude/torna al desktop,
      ☰ apre Sistema, LB/RB cambiano categoria.
- [ ] Durante un gioco, Visualizza+Y riporta alla home; A sulla card riprende il gioco.
- [ ] Avvio con Windows acceso, mouse, tastiera e due pad collegati: accedere e usare solo il pad. La home risponde e non si
      blocca; nel registro le righe "Primo piano" e "Controller".
- [ ] Home visibile ma non attiva (clic sul desktop di un secondo schermo): il primo tasto del pad la riattiva. Con un
      programma in uso davanti o sull'altro schermo, il pad non glielo toglie.
- [ ] A su una card: parte l'animazione, resta finché il gioco non è davanti, poi scompare senza mostrare la home. Ripetere con
      un gioco lento ad aprirsi e con uno in finestra; tornando alla home l'animazione non c'è più.
- [ ] Steam chiuso: avviare un suo gioco. Il logo continua a muoversi; B torna alla home e il gioco si apre comunque.
- [ ] Sistema → Comandi → Prova dei pulsanti mostra i pulsanti premuti. Ripetere con un DualSense e uno Switch Pro.

## Altre prove

- [ ] Home: l'immagine del gioco riempie tutto lo schermo, anche con uno sfondo molto largo; a sinistra, dietro logo
      e testo, è sfocata e scura come un vetro, e la sfocatura svanisce verso destra senza un bordo visibile;
      logo e testo si leggono anche su un'immagine chiara. Ripetere col tema chiaro.
- [ ] Vetro "Liquid": nessun bordo chiaro su dock, barra in alto, widget, menu e avvisi. Con "Medio" il bordo c'è ancora.
- [ ] Primo avvio dopo la 0.5.4: i giochi si aggiornano uno alla volta; quelli su Steam o Nintendo hanno il testo ufficiale in
      italiano, gli altri quello inglese di LaunchBox. La cartella `models` nei dati non c'è più.
- [ ] Dettagli di un gioco: restano solo Titolo e Modifica; cambiando titolo cambiano da soli logo, immagini e testo.
- [ ] Sistema: passando da una riga alle categorie, la descrizione in basso sparisce.
- [ ] Gioco in corso, home davanti (gioco muto), chiudere c0n50le da Gestione attività: riaprendolo il gioco riprende l'audio.
- [ ] Spegnimento da Home Assistant (docs/HOME_ASSISTANT.md): premere il pulsante sulla dashboard chiede conferma; con la
      home davanti compare l'avviso, Annulla ferma Windows; senza risposta c0n50le si chiude dopo 25 s e il PC si spegne.
      Riaprendo c0n50le subito dopo una pressione non succede niente. Con un token sbagliato il registro lo dice.
- [ ] Una descrizione lunga scorre a velocità di lettura (circa una riga ogni due secondi), con pause più lunghe in cima e in fondo.
- [ ] Sistema: scorrere in fretta le categorie (stick tenuto, LB/RB, clic veloci col mouse). Si ferma sull'ultima, la CPU
      torna a riposo e B/Esc chiude la pagina; nel registro nessun "Interfaccia bloccata".
- [ ] Avvio di un gioco: c0n50le resta aperto mentre il gioco gira, la card dice "In esecuzione" e il tempo di gioco sale.
      Ripetere con un gioco lento (Make-TestLibrary non basta: serve un exe che apra la finestra dopo qualche secondo) e
      B/Esc sulla schermata di avvio. Nel registro nessun "Sessione: Parametro non corretto".
- [ ] Schermata di avvio di un gioco senza logo e con un nome di due parole: il titolo è intero, non tagliato.
- [ ] Appena aperta la home, prima di ogni altro tasto: la prima freccia seleziona una card.

- [ ] Home: logo, dettagli e descrizione poggiano appena sopra la fila dei giochi; una descrizione breve lascia lo spazio
      libero in alto, una lunga cresce fino all'altezza dei widget e poi scorre. Ripetere con "Dimensione di logo e descrizione" a 80% e 130%.
- [ ] Pannello di casa impostato: icona di Home Assistant azzurra nell'app bar; spento Home Assistant diventa grigia entro un
      minuto o due; senza indirizzo non c'è.
- [ ] Steam ed Epic installati: i giochi compaiono con il nome del negozio e partono dal launcher.
- [ ] Due schermi: Sistema → Schermo → Schermo della home sposta la finestra.
- [ ] Scala 80% e 150% a 1080p e 4K: niente testo tagliato.
- [ ] Avvio con Windows acceso/spento; "All'accesso apri la home" spento parte nell'area di notifica.
- [ ] Chiudere la finestra con "Chiudendo resta nell'area di notifica" acceso e spento.
- [ ] Lingua inglese e ritorno a "Come Windows".
- [ ] Aggiornamento: installare 0.1.0, pubblicare 0.1.1, "Controlla adesso".
