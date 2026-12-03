# Pipeline report

## Scopo

Descrivere il sottosistema che trasforma una richiesta di report in SQL, la esegue e restituisce il risultato all'utente.

## Contesto

Il sottosistema Report è il motore dati dell'applicazione. Non interpreta il linguaggio naturale e non decide cosa chiedere: riceve una pipeline già costruita e si occupa di tradurre nomi logici, validare coerenza, generare CTE PostgreSQL, eseguire la query con parametri e ritradurre le colonne del risultato.

L'input è una richiesta di pipeline. L'output è una lista di righe, ciascuna rappresentata come dizionario da nome colonna a valore. Né il modello né la UI ricevono nomi tecnici del database.

## Flusso completo

La sequenza è sempre la stessa e l'ordine degli stadi è vincolato:

richiesta logica → traduzione → join → calcoli → filtri → raggruppamento → post-calcoli → post-filtri → ordinamento → limite → traduzione risultato.

Ogni stadio può referenziare solo colonne e alias prodotti dagli stadi precedenti. L'ordinamento viene applicato nel `SELECT` finale, non dentro una CTE, perché all'interno di una CTE l'ordine non è garantito.

## Mappa dei file

| File | Responsabilità |
|---|---|
| `Models/PipelineRequest.cs` | Contratto della pipeline e delle singole specifiche. |
| `Models/TableSelection.cs` | Tabella e campi da leggere. |
| `Models/DataAreaDto.cs` | DTO di sola presentazione per la UI. |
| `Models/SchemaGraph.cs` | Grafo delle relazioni e ricerca del percorso più breve. |
| `Mapping/SchemaMap.cs` | Mappa logico → database, operazioni, configurazione lookup. |
| `Mapping/RequestTranslator.cs` | Traduzione e validazione in ingresso. |
| `Mapping/ResultTranslator.cs` | Traduzione delle colonne in uscita. |
| `Services/PipelineReportingService.cs` | Orchestratore della esecuzione. |
| `Services/QueryContext.cs` | Stato condiviso tra gli stadi. |
| `Services/Sql.cs` | Quotazione, tipi e parametri SQL. |
| `Services/LookupService.cs` | Valori categorici e suggerimenti. |
| `Services/DataOverviewService.cs` | Panoramica delle aree di dati. |
| `Services/FieldDescriptionService.cs` | Descrizioni di tabelle e campi da `descriptions.json`. |
| `Models/FieldDescriptionModels.cs` | DTO delle descrizioni e caricamento del file. |
| `Services/Stages/IQueryStage.cs` | Contratto degli stadi. |
| `Services/Stages/JoinStage.cs` | Costruzione dei join. |
| `Services/Stages/CalcStage.cs` | Calcoli riga per riga. |
| `Services/Stages/FilterStage.cs` | Condizioni di filtro. |
| `Services/Stages/GroupStage.cs` | Raggruppamento e aggregazioni. |

Tutti i file della cartella `Mapping` appartengono al namespace coerente con la posizione.

## Modelli

### PipelineRequest

Record che raccoglie l'intera pipeline. Le tabelle sono obbligatorie; calcoli, filtri, raggruppamento, post-calcoli, post-filtri e ordinamento sono facoltativi. Il limite predefinito è 100 e viene successivamente contenuto tra 1 e 10.000.

Tipi ausiliari:

- **CalcSpec**: alias, operatore e argomenti. Gli operatori numerici sono addizione, sottrazione, moltiplicazione e divisione; quelli di data estraggono anno, mese, trimestre, giorno o anno-mese; l'arrotondamento accetta uno o due argomenti: il valore e, opzionalmente, il numero di decimali (0-6, predefinito 2). Gli argomenti possono essere colonne, alias di calcoli precedenti o costanti numeriche.
- **FilterSpec**: colonna, operatore e valore. Gli operatori disponibili sono uguale, diverso, maggiore, maggiore o uguale, minore, minore o uguale, simile, appartenenza a elenco, intervallo, vuoto e non vuoto. Le condizioni sono sempre in AND.
- **AggSpec**: funzione, colonna e alias. Sono ammesse conteggio, conteggio distinto, somma, media, minimo e massimo. L'asterisco è valido solo per `count`, non per `count_distinct`.
- **GroupSpec**: elenco di colonne di raggruppamento e di aggregazioni, entrambi nullable. Questa scelta permette sia la statistica complessiva sia il raggruppamento senza aggregazioni.
- **OrderSpec**: colonna e direzione, predefinita ascendente.

### TableSelection

Tabella e campi richiesti. È il blocco iniziale obbligatorio: senza almeno una tabella la pipeline non è valida.

### DataAreaDto

Etichetta di un'area di dati e relative etichette dei campi. Non espone nomi tecnici.

### SchemaGraph

Modello letto dal grafo delle tabelle. I nodi indicano tabella ed eventuale chiave primaria; gli archi indicano vincolo ed estremi. La ricerca esegue una BFS non orientata, ignora gli archi self-reference e restituisce gli archi dalla radice alla destinazione, oppure solleva un errore se non esiste un percorso. È usato solo dai join.

## Mapping

### SchemaMap

Caricato all'avvio dai file della mappa. Rappresenta la traduzione in tre spazi di nomi: nome del database, nome logico usato dal modello ed etichetta italiana per la UI. Ogni colonna conserva anche un flag per il tipo binario, escluso dalle panoramiche. Le operazioni sono raggruppate in insiemi separati per calcoli, aggregazioni, filtri e ordinamento e accettano indifferentemente il nome logico o quello tecnico. I lookup indicano per ogni coppia tabella.colonna se i valori vanno tenuti in cache o cercati nel database; le chiavi vengono validate perché finiscono in SQL.

### RequestTranslator

Riceve la pipeline del modello, la valida e restituisce una pipeline equivalente con nomi del database.

Mantiene uno stato con alias definiti, tabelle selezionate e campi selezionati. La traduzione segue l'ordine della pipeline. Le regole principali sono:

- almeno una tabella è obbligatoria;
- tabelle e colonne devono esistere nella mappa, con errori che elencano le alternative;
- un riferimento è una colonna qualificata o un alias già definito; le costanti numeriche sono ammesse solo nei calcoli;
- una colonna è utilizzabile solo se la tabella è presente e il campo è stato selezionato;
- gli alias dei calcoli vengono registrati dopo gli argomenti, evitando autoriferimenti;
- gli alias delle aggregazioni sono utilizzabili solo negli stadi successivi;
- per i filtri `eq`, `ne` e `in` su campi di lookup, i valori vengono sostituiti con la forma canonica del database, con suggerimenti in caso di errore.

### ResultTranslator

Operazione inversa, eseguita subito dopo la query. Calcola i nomi una volta dalle colonne della prima riga. Se due colonne producono la stessa etichetta, aggiunge tra parentesi l'etichetta della tabella; se il conflitto permane, aggiunge un suffisso numerico. Gli alias scelti dal modello restano invariati perché non sono colonne reali. Il confronto tra etichette è case-insensitive.

## Servizi

### PipelineReportingService

Orchestratore. Il metodo pubblico traduce la richiesta e la esegue. Durante l'esecuzione apre la connessione, legge i tipi reali delle colonne da `information_schema`, costruisce il contesto, crea gli stadi necessari, li converte in CTE denominate progressivamente, aggiunge ordinamento e limite finale, passa i parametri al comando e restituisce le righe già tradotte.

### QueryContext

Stato mutabile della generazione SQL: grafo, categorie di tipo delle colonne, parametri accumulati e colonne disponibili in uscita dallo stadio corrente. Ogni stadio lo aggiorna, permettendo allo stadio successivo di sapere cosa può referenziare.

### Sql

Helper interno per la quotazione degli identificatori, la normalizzazione dei riferimenti da forma con punto a forma con doppio trattino basso, la validazione degli alias, la verifica che una colonna sia disponibile, la categorizzazione dei tipi PostgreSQL e la conversione di valori JSON in parametri tipizzati. Tutti i valori esterni diventano parametri, mai testo SQL interpolato.

### LookupService

Gestisce i valori dei campi categorici. Supporta risoluzione del valore canonico, ricerca per sottostringa e riscaldamento della cache all'avvio per i campi a bassa cardinalità. La cache è lazy e rimuove i caricamenti falliti. I suggerimenti privilegiano le corrispondenze per contenimento, poi usano distanza di Levenshtein. I caratteri jolly digitati dall'utente vengono neutralizzati.

### DataOverviewService

Costruisce dalla mappa l'elenco delle aree di dati e delle etichette dei campi, escludendo le colonne binarie e deduplicando i nomi.

## Stadi

### IQueryStage

Contratto comune: riceve il nome della CTE precedente e il contesto, produce il proprio `SELECT` e aggiorna le colonne in uscita.

### JoinStage

Sempre primo stadio. Valida tabelle e campi, usa la prima tabella come radice, collega le altre tramite i percorsi più brevi del grafo, assegna alias progressivi e genera join di sinistra. Le colonne in uscita hanno la forma tabella__colonna e i campi richiesti due volte vengono deduplicati.

### CalcStage

Aggiunge colonne calcolate una alla volta, avvolgendo ogni calcolo nella sottoquery del precedente. Verifica alias, tipi e numero di argomenti. La divisione protegge dal denominatore zero. Viene usato sia prima sia dopo il raggruppamento.

### FilterStage

Genera le condizioni `WHERE` in AND. Gestisce confronti, similitudine su testo, elenchi tra 1 e 200 valori, intervalli di due valori e controlli di nullità. Non modifica le colonne in uscita. Viene usato prima e dopo il raggruppamento.

### GroupStage

Gestisce raggruppamento e aggregazioni. Sono ammessi solo raggruppamento, solo aggregazioni o entrambi. Verifica funzioni, tipi e alias duplicati; l'asterisco è riservato a `count`; somma e media richiedono colonne numeriche; minimo e massimo conservano il tipo della colonna. La clausola di raggruppamento viene emessa solo se esistono colonne di raggruppamento.

## Punti di accesso HTTP

| Endpoint | Metodo | Descrizione |
|---|---|---|
| `/api/ask` | POST | Domanda in linguaggio naturale; può produrre un report tramite il modello. |
| `/api/reports/pipeline` | POST | Esegue una pipeline scritta con nomi logici. |
| `/api/dataoverview` | GET | Elenco delle aree di dati per la UI. |
| `/api/fielddescription` | POST | Descrizioni di tabelle e campi, dati i nomi logici. |
| `/api/lookup` | GET | Elenco dei campi di lookup con modalità. |
| `/api/lookup/{tabella}/{campo}` | GET | Ricerca valori per quel campo, con parametri di query e limite. |

Questi sono gli endpoint effettivamente utilizzati. Sono stati rimossi `/api/reports/logical`, che traduceva due volte la richiesta restituendo 400, e `/api/reports/translate`, che serviva solo a ispezionare la traduzione senza eseguire la query.

Le rotte dei lookup derivano dal nome singolare del controller: il percorso è `/api/lookup`, non `/api/lookups`. Il commento e il messaggio di errore del controller riportano ancora la forma plurale (`/api/lookups`).

## Configurazione e invarianti

Le dipendenze esterne sono la stringa di connessione, i file della mappa, il grafo delle relazioni e il file delle descrizioni. Mappa, lookups, grafo e descrizioni vengono caricati all'avvio; il catalogo per il modello è descritto in `03-llm-e-fallback.md`.

Regole trasversali:

- tre spazi di nomi distinti e mai mescolati: logico, database, etichetta;
- identificatori sempre quotati e valori sempre parametrizzati;
- validazione progressiva tra stadi;
- messaggi di errore in italiano con alternative disponibili;
- la mappa è dipendenza comune di traduttori, panoramica, lookup e descrizioni;
- il grafo è usato solo dai join;
- il contesto collega tutti gli stadi.
