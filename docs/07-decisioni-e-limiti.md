# Decisioni e limiti

## Scopo

Raccogliere le scelte architetturali trasversali e i limiti noti del progetto, con il contesto necessario a capirle. I dettagli tecnici sono nei documenti da `01` a `06`; qui restano le decisioni che spiegano il perché e ciò che oggi non è supportato.

## Contesto

La versione pubblicata è una demo basata su servizi gratuiti: Render per l'hosting, Gemini come provider principale e Groq come riserva. Questi servizi non garantiscono disponibilità continua e hanno limiti di utilizzo. Da questo vincolo derivano il fallback tra provider e l'assenza di memoria della conversazione lato server.

Il progetto usa il database pubblico Northwind. I file di mappa e metadati sono in chiaro nel repository a scopo esplicativo; in un contesto con dati riservati non starebbero nel progetto.

## Decisioni

| Decisione | Contesto | Scelta | Alternativa scartata |
|---|---|---|---|
| Il modello non scrive SQL | Un LLM può generare query non valide o non sicure. | Il modello compila una `PipelineRequest` con nomi logici; il backend valida e genera il SQL. | Chiedere al modello la query diretta. |
| I dati non tornano al modello | Le righe lette consumerebbero token e potrebbero essere alterate. | I tool fermano il ciclo dopo aver eseguito la richiesta. | Passare il risultato al modello per la risposta finale. |
| Fallback solo per guasti di servizio | La demo usa provider gratuiti che possono non essere disponibili; un errore di validazione non significa che il provider sia down. | Gemini resta il provider principale; Groq subentra su 5xx, 429, errori di rete e timeout. | Passare a Groq su qualsiasi errore. |
| Memoria della chat nel frontend | L'istanza Render gratuita può essere sospesa o riavviata, quindi una memoria nel processo sarebbe volatile. | Il backend è stateless; il frontend conserva la cronologia e la rimanda nel campo `context`. Il backend usa al massimo gli ultimi tre elementi e non invia le righe dei report. | Salvare la cronologia nel database o nella memoria del processo. |
| Catalogo LLM senza etichette | Il catalogo completo consumerebbe token inutili, soprattutto con il limite del provider di riserva. | Il catalogo contiene tabelle, campi, tipi, descrizioni e operazioni, senza le etichette usate dalla UI. | Inviare al modello il catalogo completo con le etichette. |
| Regole deterministiche sulle date | Gli intervalli devono essere espliciti per evitare filtri ambigui. | Anno completo dal 1 gennaio al 31 dicembre; anno e mese dal primo all'ultimo giorno; altrimenti richiesta di chiarimenti. | Lasciare al modello la scelta degli estremi mancanti. |
| Retry limitato a due tentativi | La validazione può respingere una richiesta costruita male. | L'errore torna al modello una volta; se il secondo tentativo non è valido, l'utente riceve una richiesta di chiarimenti. | Accettare la prima richiesta anche se non valida. |
| Metadati in chiaro nel repository | Il database Northwind è pubblico e il progetto è dimostrativo. | I file di mappa, grafo, lookup, descrizioni e catalogo restano nel repository a scopo esplicativo. | Spostare i file fuori dal repository e caricarli da un percorso configurabile. |
| Descrizioni in un file separato | I testi per l'utente non devono stare nel catalogo del modello. | `descriptions.json` contiene le descrizioni con nomi logici ed è caricato all'avvio. | Mettere le descrizioni nel catalogo LLM. |
| Test nel repository, esclusi dalla publish | I test devono restare allineati al codice. | Progetto separato `StatBuilder_be.Tests` nella solution, eseguito con `dotnet test`, non incluso nella publish. | Repository separata o branch parallelo definitivo. |

## Limiti noti

| Limite | Impatto | Mitigazione |
|---|---|---|
| Il primo tentativo del modello può produrre un valore scalare per l'intervallo. | Log di retry e una chiamata extra al provider. | Prompt rafforzato e correzione al secondo tentativo. |
| Lo schema del valore dei filtri non impone un array. | Il modello può sbagliare la forma del valore. | Regole nel prompt; il backend segnala l'errore e il modello corregge. |
| `clarification` non è un tool. | Una data insufficiente, un report fallito, l'assenza di un report da spiegare o nessuna descrizione trovata producono il tipo chiarimenti. | Comportamento voluto; da rivalutare solo se serve un canale dedicato. |
| Memoria della chat limitata al frontend. | La conversazione resta utile solo finché il client conserva e rimanda il contesto; il backend usa al massimo tre elementi. | Documentato in `03-llm-e-fallback.md`; una memoria persistente richiederebbe uno store dedicato. |
| Piano Groq con circa 8.000 token al minuto. | Chiamate ravvicinate in fallback possono ricevere un errore di limite. | Mantenere Groq come riserva, non come percorso principale. |
| Cache dei lookup in memoria. | La cache si ricostruisce dopo un riavvio. | Riscaldamento all'avvio e caricamento lazy. |
| Dipendenza da PostgreSQL. | Nessun report senza database raggiungibile. | Verificare la connessione in fase di deploy. |
| Mappe e metadati statici. | Devono restare allineati tra loro; un nome mancante o rinominato produce errori di traduzione o descrizioni non trovate. | Aggiornare in modo coordinato mappa, grafo, lookup, catalogo e descrizioni quando cambia lo schema. |
| Metadati in chiaro nel repository. | Con dati riservati sarebbero esposti. | Accettabile per la demo su Northwind; in produzione vanno spostati fuori dal repository. |
| Messaggio 404 del controller lookup. | Rimanda a `/api/lookups`, mentre la rotta reale è `/api/lookup`. | Correggere il testo; la rotta effettiva resta singolare. |
| Ramo errori operazione non valida troppo ampio. | `ArgumentException` viene mappata sempre come 400, anche per errori interni. | Restringere la condizione a errori di argomento più specifici. |
| Test non collegati al deploy. | Un test fallito non blocca la pubblicazione. | Eseguire `dotnet test` nel build o in una GitHub Action prima della publish. |

## Miglioramenti futuri

- **Calcoli su colonne calcolate**: permettere di applicare nuovi calcoli a colonne già calcolate, con l'eventuale generazione di subquery.
- **Paginazione**: affiancare al limite massimo attuale un sistema di pagine o di offset per esplorare risultati estesi.
- **Pivot lato backend**: trasformare righe in colonne direttamente nel backend, senza demandare la trasformazione al frontend.

Questi punti sono riportati anche nel `README.md` e non fanno parte del comportamento attuale.

## Verifica

La traduzione, gli stadi della pipeline, `Sql` e `SchemaGraph` sono coperti dalla suite automatica descritta in `06-test.md`. Fallback, retry e memoria della chat sono verificati manualmente sull'endpoint di chat e restano osservabili nei log.
