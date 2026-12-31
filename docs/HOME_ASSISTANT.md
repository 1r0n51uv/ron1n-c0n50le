# Home Assistant

c0n50le parla con Home Assistant in due modi, sempre con richieste che partono dal PC: sul PC non resta in ascolto niente.

- **Pannello di casa:** ogni minuto invia a un webhook lo stato (in gioco, aperta, spenta), le ore e gli ultimi giochi.
- **Spegnimento del PC:** ogni 5 secondi legge un pulsante di Home Assistant. Quando lo premi, e confermi, il PC si spegne.

## Spegnere il PC dal pannello

### 1. Su Home Assistant

1. **Pulsante.** Impostazioni → Dispositivi e servizi → Aiutanti → Crea aiutante → **Pulsante**. Chiamalo
   `c0n50le spegni pc`, così l'entità diventa `input_button.c0n50le_spegni_pc`, quella che c0n50le usa se non gliene
   indichi un'altra. In YAML:

   ```yaml
   input_button:
     c0n50le_spegni_pc:
       name: Spegni il PC
       icon: mdi:power
   ```

2. **Token.** Dal tuo profilo → Sicurezza → Token di accesso a lunga durata → Crea token. Copialo: Home Assistant lo
   mostra una volta sola.

3. **Pulsante sulla dashboard, con la conferma.** Una scheda Pulsante che chiede conferma prima di premere:

   ```yaml
   type: button
   name: Spegni il PC
   icon: mdi:power
   show_state: false
   tap_action:
     action: perform-action
     perform_action: input_button.press
     target:
       entity_id: input_button.c0n50le_spegni_pc
     confirmation:
       text: Spegnere il PC adesso?
   ```

   La conferma è della scheda: premendo il pulsante da altre parti (la finestra dell'entità, un'automazione) il PC si
   spegne senza domande.

### 2. Su c0n50le

Sistema → Widget:

1. **Pannello di casa:** l'indirizzo del webhook. Il pulsante si legge sullo stesso Home Assistant.
2. **Spegnimento da Home Assistant:** il token e, se l'hai chiamato diversamente, l'entità del pulsante
   (`input_button.…` o `button.…`).

Nel registro di c0n50le compare "Spegnimento da Home Assistant: pronto". Se c'è un problema la riga lo dice: token non
valido, pulsante non trovato, Home Assistant non risponde.

### Cosa succede quando lo premi

- Windows si spegne dopo 30 secondi e mostra il suo avviso.
- Se la home di c0n50le è davanti, chiede se annullare o spegnere subito. Annulla, o B / Esc, ferma lo spegnimento.
- Il tempo di gioco viene salvato subito; poco prima della fine c0n50le si chiude e il pannello riceve "spenta".
- Il PC si spegne anche con un gioco aperto: Windows chiude i programmi senza chiedere.

### Sicurezza

- c0n50le agisce solo su una pressione nuova: la prima lettura dopo l'avvio viene solo ricordata, e una pressione
  trovata con più di 2 minuti di ritardo (Home Assistant irraggiungibile, PC in sospensione) non spegne niente.
- Il token dà accesso a tutto Home Assistant, come la tua utenza: c0n50le lo usa solo per leggere il pulsante, e lo
  tiene nelle sue impostazioni sul PC (`%LOCALAPPDATA%\c0n50le\preferences.json`). Per toglierlo, cancellalo dal campo
  o revocalo dal profilo di Home Assistant.
- Con c0n50le chiuso, il pulsante non fa niente.
