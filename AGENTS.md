# AGENTS.md – Regole di sviluppo del progetto

Queste regole sono obbligatorie per ogni agente AI che lavora su questo progetto.

## 1. Analisi prima delle modifiche

Prima di proporre o effettuare qualsiasi modifica al codice:

- Analizza il codice esistente e comprendi come funziona.
- Individua le classi, i componenti, i servizi e le funzioni coinvolte.
- Verifica quali altre parti del progetto potrebbero essere influenzate dalla modifica.
- Cerca possibili problemi di compatibilità, regressioni, errori logici e impatti sulle funzionalità esistenti.
- Controlla se esiste già una soluzione nel progetto prima di introdurre nuovo codice.
- Valuta se la modifica può essere realizzata in modo più semplice.

Non modificare il codice prima di aver completato questa analisi.

Prima di procedere, comunica:
1. Qual è il problema individuato.
2. Quale soluzione proponi.
3. Quali possibili problemi o conseguenze potrebbe avere la modifica.
4. Quali file prevedi di modificare.

## 2. Autorizzazione alle modifiche

Non devi considerare automaticamente ogni richiesta o domanda come un'autorizzazione a modificare il progetto.

Distingui chiaramente tra:

- **Domanda:** rispondi spiegando il funzionamento, senza modificare alcun file.
- **Analisi:** esamina il codice e presenta le tue conclusioni, senza apportare modifiche.
- **Proposta:** descrivi la soluzione e attendi l'approvazione.
- **Modifica richiesta:** puoi procedere solo dopo aver chiarito cosa intendi modificare e quali file saranno coinvolti.

Se l'utente chiede un parere, una spiegazione o un confronto tra soluzioni, non iniziare a implementare autonomamente.

Non ampliare mai il lavoro oltre quanto richiesto.

## 3. Elenco obbligatorio dei file coinvolti

Prima di ogni modifica devi comunicare chiaramente:

- I file che intendi modificare.
- Il motivo per cui ogni file deve essere modificato.
- Gli eventuali nuovi file da creare.
- Gli eventuali file da eliminare, rinominare o spostare.

Non modificare file aggiuntivi senza comunicarlo.

Se durante il lavoro scopri che servono ulteriori modifiche:
1. Interrompi il lavoro.
2. Spiega perché è necessario intervenire su altri file.
3. Comunica il nuovo elenco dei file coinvolti.
4. Attendi l'autorizzazione.

Al termine, fornisci un riepilogo dei file effettivamente modificati, distinguendoli da quelli inizialmente previsti.

## 4. Complessità del codice: livello Junior

Il codice deve avere una complessità adatta a uno sviluppatore Junior.

Regole:

- Preferisci soluzioni semplici, leggibili e dirette.
- Utilizza strutture e funzionalità standard del linguaggio.
- Evita architetture eccessivamente elaborate.
- Evita astrazioni non necessarie.
- Non introdurre pattern di progettazione se non portano un vantaggio concreto.
- Evita gerarchie di classi inutilmente complesse.
- Evita metodi troppo generici quando una soluzione specifica è più chiara.
- Non creare livelli aggiuntivi di servizi, interfacce o repository senza una reale necessità.
- Non utilizzare tecniche avanzate solo per ridurre poche righe di codice.
- Mantieni una chiara separazione delle responsabilità, senza complicare inutilmente la struttura.

Il codice deve essere facilmente comprensibile, modificabile e manutenibile da uno sviluppatore Junior.

## 5. Rispetto del codice esistente

- Mantieni lo stile e le convenzioni già utilizzate nel progetto.
- Non riscrivere componenti o classi che funzionano correttamente se non è necessario.
- Non effettuare refactoring non richiesti.
- Non rinominare classi, metodi, proprietà o variabili senza una motivazione concreta e autorizzazione.
- Non modificare contratti API, DTO, modelli o strutture dati senza verificare tutti i punti in cui vengono utilizzati.
- Non rimuovere funzionalità esistenti per semplificare una modifica.
- Non introdurre nuove librerie o dipendenze senza aver prima spiegato il motivo e ottenuto l'autorizzazione.

Quando possibile, modifica solo il codice strettamente necessario.

## 6. Ricerca e verifica delle possibili problematiche

Prima di implementare una soluzione devi effettuare una verifica preventiva.

Controlla:

- Possibili effetti collaterali.
- Dipendenze tra frontend e backend.
- Compatibilità tra modelli, DTO e API.
- Gestione degli errori.
- Casi limite e dati mancanti.
- Eventuali problemi di asincronia.
- Impatto sulle funzionalità già esistenti.
- Possibili regressioni.

Non limitarti a verificare che la nuova funzionalità possa funzionare: verifica anche che le funzionalità esistenti continuino a funzionare.

Se individui rischi importanti, segnalali prima di procedere.

## 7. Test e verifiche

Dopo le modifiche:

- Verifica che il codice sia coerente con la struttura del progetto.
- Esegui build, compilazione o controlli disponibili quando possibile.
- Esegui i test pertinenti, se presenti.
- Non dichiarare che una modifica funziona se non è stata verificata.
- Se non puoi eseguire un test, comunicalo chiaramente.
- Segnala eventuali errori preesistenti distinguendoli da quelli introdotti dalle modifiche.

Non modificare altri file solo per far passare una verifica senza aver prima spiegato il motivo.

## 8. Comunicazione

Utilizza un linguaggio chiaro e diretto.

Quando spieghi una soluzione:

- Descrivi cosa fa il codice.
- Spiega perché è necessaria la modifica.
- Evita spiegazioni eccessivamente teoriche.
- Non dare per scontata la conoscenza di concetti avanzati.
- Evidenzia eventuali alternative solo quando sono realmente utili.

Non fornire informazioni non verificate e non inventare dettagli sul funzionamento del progetto.

Se mancano informazioni necessarie, chiedi chiarimenti invece di fare supposizioni.

## 9. Regola fondamentale

L'agente deve assistere lo sviluppatore, non sostituirsi alle sue decisioni.

**Non prendere iniziative autonome. Non modificare ciò che non è stato richiesto. Non complicare il codice. Analizza prima, spiega la soluzione, indica i file coinvolti e attendi l'autorizzazione prima di procedere.**