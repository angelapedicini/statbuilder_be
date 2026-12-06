# LLM e fallback

## Scopo

Descrivere la parte dell'applicazione che interpreta le domande in linguaggio naturale, sceglie quale operazione compiere e costruisce la richiesta di report. Copre la cartella `ToolCalling`, i controller che la espongono, il middleware errori e la configurazione iniziale.

## Ruolo e idea generale

L'applicazione non chiede al modello di scrivere SQL. Il modello può solo scegliere tra cinque funzioni: costruire una richiesta di report secondo uno schema rigido, mostrare la panoramica dei dati disponibili, descrivere tabelle o campi, spiegare un report già eseguito oppure dichiarare che la domanda è fuori ambito. Il codice riceve la richiesta, la esegue e restituisce i dati. Questa separazione evita SQL arbitrario e garantisce che ogni report passi dalla validazione descritta in `02-pipeline-report.md`.

I dati prodotti non tornano mai al modello: i tool fermano il ciclo di function calling. Questo riduce il consumo di token ed evita che i risultati vengano modificati dal modello.

La versione pubblicata è una demo basata su servizi gratuiti (Render, Gemini e Groq), che non garantiscono disponibilità continua. Da questo vincolo derivano due scelte descritte più avanti: un provider di riserva per la chat e l'assenza di memoria della conversazione lato server.

## Componenti

| File | Responsabilità |
|---|---|
| `ToolCalling/ToolCatalog.cs` | Nomi, descrizioni e tipi di risposta dei tool. |
| `ToolCalling/PipelinePrompt.cs` | Testo del prompt di sistema. |
| `ToolCalling/Services/AskService.cs` | Coordinamento tra modello, tool e servizi applicativi. |
| `ToolCalling/Tools/` | Un handler per tool: report, panoramica, descrizioni, spiegazione e fuori ambito. |
| `ToolCalling/Services/FallbackChatClient.cs` | Passaggio a Groq solo per guasti del provider primario. |
| `ToolCalling/Models/AskRequest.cs` | Corpo della richiesta in ingresso e elementi di contesto. |
| `ToolCalling/Models/AskResponse.cs` | Forma uniforme della risposta in uscita. |
| `ToolCalling/Models/ReportData.cs` | Contenuto specifico per il tool di report. |
| `Report/Services/FieldDescriptionService.cs` | Descrizioni di tabelle e campi da `descriptions.json`. |
| `Report/Models/FieldDescriptionModels.cs` | DTO delle descrizioni e caricamento del file. |
| `Controllers/AskController.cs` | Endpoint di chat. |
| `Controllers/FieldDescriptionController.cs` | Endpoint diretto per le descrizioni. |
| `Middleware/ErrorHandlerMiddleware.cs` | Traduzione delle eccezioni in risposte HTTP. |
| `Program.cs` | Configurazione di modelli, servizi, CORS e middleware. |
| `northwind_llm.json` | Catalogo di tabelle, campi e operazioni dato al modello. |
| `descriptions.json` | Descrizioni e note di tabelle e campi. |

## Catalogo dei tool

| Costante nel catalogo | Valore | Tipo di risposta | Uso |
|---|---|---|---|
| Nome tool report | `build_report_request` | `report` | Report, elenchi, totali, analisi sui dati. |
| Nome tool panoramica | `get_data_overview` | `overview` | Domande su quali dati siano disponibili. |
| Nome tool descrizioni | `describe_fields` | `fieldDescriptions` | Domande sul significato o sul contenuto di tabelle e campi. |
| Nome tool spiegazione | `explain_report` | `explanation` | Domande su come è stato costruito un report precedente. |
| Nome tool fuori ambito | `out_of_scope` | `outOfScope` | Domande non pertinenti ai dati aziendali. |
| Tipo chiarimenti | non è un tool | `clarification` | Report non riuscito, nessun report da spiegare o nessuna descrizione trovata. |

Il catalogo contiene anche le descrizioni passate al meccanismo di function calling. Aggiungere un tool significa aggiungere qui nome, descrizione e tipo, creare una classe che implementa `IToolHandler` nella cartella `Tools` e registrarla in `Program.cs`.

## Prompt e catalogo dei dati

Il prompt di sistema riporta nome e descrizione del tool di report e il contenuto di `northwind_llm.json`; le descrizioni degli altri tool vengono passate al meccanismo di function calling tramite le opzioni della chat. Il testo del prompt è separato dalla logica: le istruzioni al modello si modificano in `PipelinePrompt.cs`, senza toccare il tool calling.

Il catalogo descrive tabelle, campi e operazioni divise in calcoli, parti di data, aggregazioni, filtri e ordinamento. Il file occupa 17.894 byte e non contiene le etichette. La struttura essenziale è: 14 tabelle, 90 campi e 29 operazioni.

Il modello deve usare i nomi logici, non le etichette. Nei campi delle tabelle scrive solo il nome della colonna; in colonna, argomenti, raggruppamento e aggregazioni scrive la forma tabella.campo. Deve rispettare l'ordine degli stadi della pipeline e spiegare in una o due frasi quali tabelle e campi ha scelto. Se la richiesta non è realizzabile deve avvicinarsi ai campi disponibili senza inventarne.

Il prompt elenca esplicitamente le chiavi JSON esatte della richiesta e stabilisce che il nome di un'operazione del catalogo va sempre nei campi dedicati all'operatore. La precisazione è necessaria perché i nomi delle operazioni nel catalogo sono italiani e devono essere interpretati come operatori, non come chiavi arbitrarie.

Il prompt mostra anche l'oggetto completo degli argomenti, con `request` ed `explanation` al primo livello e la richiesta di report dentro `request`, così il modello colloca le sezioni nella struttura attesa. Una sezione dedicata distingue inoltre i calcoli riga per riga dalle aggregazioni del raggruppamento e ricorda che un alias esiste solo dopo lo stadio che lo definisce: `somma`, `media` e `conta` vanno in `group.aggregations`, non in `calcs`.

Le regole sulle date sono esplicite. Se l'utente indica solo un anno, il filtro intervallo usa il primo gennaio e il 31 dicembre di quell'anno. Se indica anno e mese, usa il primo e l'ultimo giorno del mese. Se la data non basta a determinare l'intervallo, il modello non deve inventare gli estremi e deve chiedere all'utente una data di inizio e una data di fine. Queste regole valgono per i filtri: per raggruppare per anno o mese si usano i calcoli dedicati.

Il catalogo dell'LLM, la mappa del database e il file delle descrizioni sono tre file distinti ma complementari: il primo parla al modello con nomi logici, il secondo permette al backend di tradurre quei nomi in nomi reali, il terzo fornisce i testi delle descrizioni.

## Flusso di una richiesta

1. Il controller riceve la domanda e un eventuale contesto di report precedenti, poi chiama il servizio. Non sa quale tool verrà usato.
2. Il servizio costruisce i messaggi: prompt di sistema, coppie domanda/richiesta dei report precedenti, domanda attuale. Vengono considerati al massimo gli ultimi tre elementi di contesto. Le righe dei report precedenti non vengono inviate.
3. Le opzioni di chat obbligano il modello a chiamare uno dei tool, con temperatura zero per ridurre la variabilità.
4. Se il modello sceglie il report, riceve la pipeline e la spiegazione. Il servizio esegue la pipeline tramite il sottosistema Report. In caso di successo salva la risposta di tipo report e ferma il ciclo.
5. Se la richiesta non è valida, l'errore viene rimandato al modello perché corregga e richiami il tool. Sono ammessi al massimo due tentativi, il primo incluso. Superato il limite, si restituisce una richiesta di chiarimenti all'utente.
6. Se il modello sceglie la panoramica, il servizio legge le aree di dati e ferma il ciclo, restituendo il tipo overview.
7. Se il modello sceglie `describe_fields`, il servizio cerca i nomi logici in `descriptions.json` e restituisce le descrizioni trovate. Se nessun nome è trovato, risponde con `clarification`.
8. Se sceglie `explain_report`, il modello scrive la spiegazione di un report presente nel contesto; senza report precedenti si risponde con `clarification`.
9. Se sceglie `out_of_scope`, il servizio restituisce il testo fisso per le domande fuori ambito.
10. Se nessun tool produce una risposta, viene restituita comunque una richiesta di chiarimenti anziché un errore.

Il contesto della chiamata di funzione viene letto prima degli await, perché dopo un'attesa potrebbe non essere più disponibile.

## Memoria della conversazione

La memoria della chat non è persistita nel backend né nel database. Il backend è stateless: a ogni chiamata `POST /api/ask` riceve la domanda e un contesto opzionale, lo utilizza per quella richiesta e non conserva nulla per le chiamate successive.

La cronologia è mantenuta dal frontend, che la rimanda nel campo `context` a ogni chiamata. Il backend considera al massimo gli ultimi tre elementi e non allega le righe dei report precedenti. In pratica la memoria copre poche conversazioni: è il frontend a decidere quanto conservarne, mentre il backend impone comunque un limite alla parte utilizzata.

Questa scelta è stata pianificata insieme ai limiti dei servizi gratuiti. La demo è pubblicata su Render con piano gratuito, dove l'istanza può essere sospesa o riavviata: una memoria nel processo del backend sarebbe comunque volatile. Evitare uno store su database o backend riduce costi e complessità ed è coerente con un modello in cui la sessione appartiene al client. Una memoria persistente e multi-sessione richiederebbe un'implementazione dedicata, fuori dal perimetro attuale.

## Forma delle risposte

La risposta ha sempre la stessa struttura: testo della domanda originale, tipo, testo per l'utente e dati specifici del tool.

| Tipo | Contenuto dei dati | Origine del testo |
|---|---|---|
| `report` | Richiesta costruita e righe del risultato. | Spiegazione scritta dal modello. |
| `overview` | Aree di dati ed etichette dei campi. | Breve frase scritta dal modello. |
| `fieldDescriptions` | Elenco delle descrizioni trovate. | Breve frase scritta dal modello. |
| `explanation` | Assente. | Spiegazione scritta dal modello (3-6 frasi). |
| `outOfScope` | Assente. | Testo fisso per le domande fuori ambito. |
| `clarification` | Assente. | Testo fisso; usato per report fallito, nessun report da spiegare o nessuna descrizione trovata. |

Il frontend usa il tipo per decidere come presentare i dati. La richiesta inclusa nel tipo report è quella costruita dal modello con nomi logici; le righe sono già tradotte in etichette leggibili.

## Endpoint esposti

| Endpoint | Metodo | Descrizione |
|---|---|---|
| `/api/ask` | POST | Domanda in linguaggio naturale, con contesto opzionale. |
| `/api/reports/pipeline` | POST | Esecuzione di una pipeline. |
| `/api/dataoverview` | GET | Aree di dati per la UI. |
| `/api/fielddescription` | POST | Descrizioni di tabelle e campi, dati i nomi logici. |
| `/api/lookup` | GET | Elenco dei campi di lookup. |
| `/api/lookup/{tabella}/{campo}` | GET | Ricerca dei valori per un campo. |

Solo la prima passa dal modello. Gli altri endpoint sono operazioni dirette sui servizi.

## Configurazione dei modelli

All'avvio vengono configurati due provider di chat: Gemini, principale, e Groq, di riserva. Entrambi vengono avvolti nel middleware per la chiamata di funzioni.

Il provider di riserva è legato alla pubblicazione dimostrativa: la demo utilizza servizi gratuiti, che possono essere temporaneamente non disponibili o soggetti a limiti. Il fallback serve a mantenere l'applicazione utilizzabile in questi casi, non a distribuire il carico o a scegliere il provider migliore per ogni richiesta.

`AskService` riceve il client con fallback, che usa Gemini per ogni chiamata e passa a Groq solo quando il primario è fuori servizio. Attivano il fallback gli errori di connessione HTTP, i timeout, le risposte 5xx o 429 e gli errori interni del provider. Non lo attivano le risposte 4xx, gli errori di validazione della pipeline, gli errori prodotti dai tool, le risposte incomplete o le richieste di chiarimenti: in quei casi risponde Gemini, seguendo le regole già descritte. La cancellazione richiesta dal client non viene mai trasformata in fallback.

Il fallback non copre lo streaming, che non viene usato. Se il guasto sopraggiunge dopo che un tool ha già risposto, la chiamata riparte dal principio con Groq e il tool può essere eseguito una seconda volta.

L'account Groq configurato ha un limite di circa 8.000 token al minuto: il fallback funziona su richiesta singola, ma chiamate ravvicinate possono ricevere un errore di limite. Non è un difetto del codice, è un limite del piano: va tenuto presente prima di usare Groq come percorso principale.

Alcuni valori presenti in configurazione, come provider (primario e di riserva), URL di base, sforzo di ragionamento e massimo di token, non vengono letti dal codice. In particolare l'URL di base del primario è un endpoint OpenAI-compatible, non utilizzabile dal client nativo: collegarlo produce un errore di route non trovata.

Nel repository le credenziali e la stringa di connessione sono vuote (`appsettings.json`); il progetto ha un `UserSecretsId` e i valori vanno forniti tramite user-secrets o variabili d'ambiente. Non vanno versionati.

## Gestione degli errori

Il middleware intercetta le eccezioni e restituisce sempre una risposta JSON con esito negativo e messaggio. La mappatura è:

| Eccezione | Stato HTTP | Messaggio |
|---|---|---|
| Richiesta annullata dal client | nessuna risposta | solo log informativo. |
| Argomento non valido | 400 | messaggio dell'eccezione. |
| Errore PostgreSQL su colonne o dati | 400 | messaggio del database. |
| Altro errore PostgreSQL | 500 | messaggio generico, dettaglio solo nel log. |
| Sovraccarico del provider primario | 503 | invito a riprovare. |
| Servizio esterno sovraccarico o limitato | 503 | invito a riprovare. |
| Altro errore di comunicazione esterna | 502 | messaggio generico. |
| Operazione non valida | 400 | messaggio dell'eccezione. |
| Qualsiasi altro errore | 500 | messaggio generico. |

Il ramo per le operazioni non valide è segnalato nel codice come provvisorio: il framework solleva quel tipo di eccezione anche per errori interni, quindi andrebbe ristretto a favore di errori di argomento più specifici.

## Avvio dell'applicazione

- configura CORS per le origini lette da `Cors:AllowedOrigins`;
- carica la mappa del database, il grafo delle relazioni e le descrizioni dal disco;
- registra i servizi di traduzione, pipeline, lookup e panoramica;
- registra il client di chat e il servizio di domanda;
- abilita controller e OpenAPI in sviluppo;
- esegue il riscaldamento della cache dei lookup;
- inserisce il middleware di errori, CORS, reindirizzamento HTTPS, autorizzazione e routing dei controller.

La mappa, il grafo e le descrizioni vengono letti dalla cartella di esecuzione dell'applicazione, mentre il catalogo per il modello viene letto dalla cartella radice del contenuto.

## Convenzioni e note


Ogni tool ha il proprio handler in `ToolCalling/Tools/`; `AskService` crea le funzioni, le passa al modello e raccoglie la risposta. Il retry del report vive in `BuildReportHandler`, gli altri handler terminano il ciclo subito e costruiscono direttamente la risposta del tool.

Il retry riguarda il filtro intervallo: il primo tentativo può produrre un valore scalare invece di un array di due date, il backend segnala l'errore al modello e il secondo tentativo corregge. Le regole nel prompt migliorano il risultato finale ma non eliminano il primo tentativo, perché lo schema generato per il valore non impone il tipo array.
