<div align="center">

<img src="src/C0n50le/Assets/logo.png" width="128" alt="Logo di c0n50le">

# c0n50le

**La tua libreria PC, pronta da giocare dal divano.**

[![Ultima release](https://img.shields.io/github/v/release/1r0n51uv/ron1n-c0n50le?label=release&style=for-the-badge&color=FF2A2A)](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest)
[![Data della release](https://img.shields.io/github/release-date/1r0n51uv/ron1n-c0n50le?label=pubblicata&style=for-the-badge)](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest)
[![Download](https://img.shields.io/github/downloads/1r0n51uv/ron1n-c0n50le/total?label=download&style=for-the-badge)](https://github.com/1r0n51uv/ron1n-c0n50le/releases)
[![CI](https://img.shields.io/github/actions/workflow/status/1r0n51uv/ron1n-c0n50le/ci.yml?branch=main&label=CI&style=for-the-badge)](https://github.com/1r0n51uv/ron1n-c0n50le/actions/workflows/ci.yml)
[![build release](https://img.shields.io/github/actions/workflow/status/1r0n51uv/ron1n-c0n50le/release.yml?label=build%20release&style=for-the-badge)](https://github.com/1r0n51uv/ron1n-c0n50le/actions/workflows/release.yml)

[![Ultimo commit](https://img.shields.io/github/last-commit/1r0n51uv/ron1n-c0n50le?label=ultimo%20commit&style=flat-square)](https://github.com/1r0n51uv/ron1n-c0n50le/commits/main)
[![Commit al mese](https://img.shields.io/github/commit-activity/m/1r0n51uv/ron1n-c0n50le?label=commit%20al%20mese&style=flat-square)](https://github.com/1r0n51uv/ron1n-c0n50le/commits/main)
[![Licenza](https://img.shields.io/badge/Licenza-AGPL--3.0-blue?style=flat-square)](LICENSE)
[![Windows](https://img.shields.io/badge/Windows-10%20e%2011%20%C2%B7%20x64-0078D4?style=flat-square)](#download)
[![WinUI](https://img.shields.io/badge/WinUI-3-0078D4?style=flat-square)](#sviluppo)
[![.NET](https://img.shields.io/badge/.NET-8-512BD4?style=flat-square&logo=dotnet&logoColor=white)](#sviluppo)
[![Controller](https://img.shields.io/badge/Controller-Xbox%20%C2%B7%20PlayStation%20%C2%B7%20Switch%20Pro-107C10?style=flat-square)](#-funzionalità)
[![Lingue](https://img.shields.io/badge/Lingue-italiano%20e%20inglese-009246?style=flat-square)](#descrizioni-in-italiano-e-inglese)

📦 **[Scarica l’installer](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest/download/C0n50le-Setup-x64.exe)** · [Versione portatile](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest/download/C0n50le-Portable-x64.zip) · [Tutte le release](https://github.com/1r0n51uv/ron1n-c0n50le/releases)

![La home di c0n50le](docs/screenshots/home.jpg)

</div>

---

c0n50le porta la tua libreria PC in una home ispirata a tvOS. Scegli un gioco nel dock per vedere artwork, logo e descrizione a tutto schermo. Avvialo dalla card e torna alla home quando vuoi cambiare gioco. Puoi usare anche mouse e tastiera.

## ✨ Funzionalità

- **Una libreria, più sorgenti.** Rileva i giochi di Steam ed Epic, legge una cartella organizzata con una sottocartella per gioco e permette di aggiungere eseguibili a mano. Gli ultimi giocati compaiono per primi.
- **Copertine, sfondi e loghi.** L'abbinamento con LaunchBox Games Database è automatico quando il titolo è riconosciuto con certezza. Puoi anche cercare un altro titolo e vedere l'anteprima prima di confermare.
- **Avvia, torna alla home, riprendi.** Premi <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F11</kbd> oppure <kbd>Visualizza</kbd> + <kbd>Y</kbd> sul controller per tornare alla home durante una partita. Seleziona di nuovo la card per riprendere il gioco aperto. Alla chiusura del gioco, la home riappare da sola.
- **Dal controller al mouse, al volo.** Con i controller Xbox, PlayStation e Switch Pro l'interfaccia evidenzia l'elemento selezionato, mostra i suggerimenti dei pulsanti e nasconde il puntatore. Muovi il mouse o premi un tasto per cambiare modalità.
- **La home come la vuoi tu.** Tema chiaro o scuro, barra in alto e dock in Liquid Glass regolabile su tre profondità o disattivabile, menu contestuali, suoni, musica e tour guidato.
- **Widget nella home.** Meteo della tua città (Open-Meteo), titoli da un feed RSS o Atom a scelta e una galleria che scorre le foto di una cartella, tutto configurabile in Sistema → Widget.
- **Comandi e manutenzione integrati.** Impostazioni per schermo e scala, prova del controller, icona nell'area di notifica, avvio con Windows, diagnostica e aggiornamenti da GitHub con verifica SHA-256.
- **Screenshot e registrazioni.** Due combinazioni del controller salvano uno screenshot o un video dello schermo, anche durante una partita.
- **Ore di gioco.** Ogni card mostra da quanto giochi a quel titolo. Il tempo si conta per i giochi avviati da c0n50le, finché restano aperti.
- **Pannello di casa.** Con un webhook di Home Assistant, da impostare in Sistema → Widget, i giochi e le ore compaiono anche sul tablet di casa. Senza indirizzo non viene inviato nulla.
- **Spegnimento da Home Assistant.** Un pulsante sul pannello di casa spegne il PC, dopo la conferma; dal PC si può annullare. Come configurarlo: [docs/HOME_ASSISTANT.md](docs/HOME_ASSISTANT.md).
- **Batteria dei controller.** Un widget mostra la carica dei controller collegati.

### Descrizioni in italiano e inglese

Le descrizioni seguono la lingua dell'interfaccia. La ricerca su Wikipedia parte dal titolo e può trovare anche giochi PlayStation, Xbox, Nintendo o titoli aggiunti manualmente, senza richiedere un ID Steam. La copertura dipende dalle voci disponibili e la ricerca riguarda i metadati dei titoli in libreria. Ogni descrizione viene salvata per titolo e lingua con un link alla fonte.

In italiano la descrizione resta vuota se manca una voce riconosciuta. In inglese sono disponibili anche le descrizioni di LaunchBox e Steam.

## 📸 Screenshot

| Menu di una card | Dettagli e immagini |
| :---: | :---: |
| ![Menu contestuale di un gioco](docs/screenshots/menu.jpg) | ![Dettagli e immagini di un gioco](docs/screenshots/dettagli.jpg) |

| Comandi | Aspetto e suoni |
| :---: | :---: |
| ![Sistema, Comandi](docs/screenshots/comandi.jpg) | ![Sistema, Aspetto e suoni](docs/screenshots/aspetto.jpg) |

Nelle immagini, le card di esempio che la home mostra finché non aggiungi i tuoi giochi.

## Download

**Requisiti:** Windows 10 o 11 a 64 bit (x64).

| Versione | Come si usa |
| --- | --- |
| [Scarica l'installer](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest/download/C0n50le-Setup-x64.exe) | Installa per l'utente corrente senza permessi di amministratore. Supporta gli aggiornamenti automatici. |
| [Scarica la versione portatile](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest/download/C0n50le-Portable-x64.zip) | Estrai lo ZIP e avvia l'eseguibile. I dati restano in `c0n50le_Data`, accanto all'eseguibile. |

[Vedi l'ultima release e le note](https://github.com/1r0n51uv/ron1n-c0n50le/releases/latest).

## Sviluppo

L'app usa WinUI 3 e .NET 8. Per compilarla serve il .NET SDK 8 su Windows. Per creare l'installer serve anche Inno Setup 6.

```powershell
dotnet test tests/C0n50le.Tests
dotnet build src/C0n50le/C0n50le.csproj -c Debug -r win-x64 -p:Platform=x64
./build/Publish-C0n50le.ps1 -Version X.Y.Z
```

- [App WinUI 3](src/C0n50le) · [Logica applicativa](src/C0n50le.Core) · [Test xUnit](tests/C0n50le.Tests)
- [Piano e scelte di design](docs/PLAN.md) · [Guida alle prove manuali](docs/TESTING.md) · [Libreria di giochi finti](tools/TestGames)

Il [workflow Release](https://github.com/1r0n51uv/ron1n-c0n50le/actions/workflows/release.yml) pubblica i pacchetti quando viene creato un tag `v*`.

## 🙌 Crediti e licenza

c0n50le nasce dalla home di [Console Mode](https://github.com/lippdev/consolemode) di lippdev e dalla libreria a card di RON1N Mode. Immagini e dati dei giochi da [LaunchBox Games Database](https://gamesdb.launchbox-app.com), Steam e Wikipedia; meteo da [Open-Meteo](https://open-meteo.com). I giochi, i loghi e le immagini negli screenshot sono dei rispettivi proprietari; c0n50le non è affiliata a nessuno di loro.

Distribuita con licenza [GNU AGPL 3.0](LICENSE) · [Avvisi di terze parti](THIRD_PARTY_NOTICES.md)
