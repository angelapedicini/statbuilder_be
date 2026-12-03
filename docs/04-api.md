# API

## Scopo

Descrivere gli endpoint esposti, la forma delle richieste e il significato delle risposte.

## Contesto

L'API è consumata da un frontend che invia domande in linguaggio naturale e riceve risposte eterogenee: report, panoramica dei dati, descrizioni, spiegazioni, domande fuori ambito o richiesta di chiarimenti. Per questo la risposta della chat ha un campo discriminator che indica come interpretare i dati.

## Convenzioni comuni

| Aspetto | Regola |
|---|---|
| Formato | JSON per richieste e risposte. |
| Metodi | Post per operazioni che eseguono logica, Get per letture. |
| Errori | Risposta JSON con esito negativo e messaggio. |
| CORS | Origini lette da `Cors:AllowedOrigins`; valore predefinito `http://localhost:5173`. |
| OpenAPI | Disponibile solo in ambiente di sviluppo. |
| Nomi | Logici lato chiamante, tradotti dal backend. |

## Endpoint

### Chat

Post su `/api/ask` riceve una domanda e un contesto opzionale. Il contesto è una lista di elementi, ciascuno composto da un messaggio utente precedente e dalla richiesta di report già eseguita. Il backend considera al massimo gli ultimi tre elementi e non invia al modello le righe dei report precedenti.

La risposta contiene sempre la domanda originale, il tipo, un testo per l'utente e i dati specifici del tipo.

| Tipo | Significato | Dati restituiti |
|---|---|---|
| `report` | La pipeline è stata costruita ed eseguita. | Richiesta costruita e righe del risultato. |
| `overview` | L'utente ha chiesto quali dati sono disponibili. | Aree di dati ed etichette dei campi. |
| `fieldDescriptions` | L'utente ha chiesto cosa contengono tabelle o campi. | Descrizioni e note trovate. |
| `explanation` | L'utente ha chiesto come è stato costruito un report precedente. | Nessun dato; il testo contiene la spiegazione. |
| `outOfScope` | La domanda non riguarda i dati aziendali. | Nessun dato; testo fisso. |
| `clarification` | Il report non è riuscito, non c'era un report da spiegare o non sono state trovate descrizioni. | Nessun dato. |

### Pipeline

Post su `/api/reports/pipeline` esegue direttamente una pipeline scritta con nomi logici, senza passare dal modello. È l'endpoint usato per verificare la traduzione e per chiamate già strutturate.

| Sezione | Obbligatoria | Contenuto |
|---|---|---|
| Tabelle | sì | Tabella e campi da leggere. |
| Calcoli | no | Alias, operatore e argomenti. |
| Filtri | no | Colonna, operatore e valore. |
| Raggruppamento | no | Colonne di gruppo e aggregazioni. |
| Post-calcoli | no | Calcoli dopo il raggruppamento. |
| Post-filtri | no | Filtri dopo il raggruppamento. |
| Ordinamento | no | Colonna e direzione. |
| Limite | no | Predefinito 100, contenuto tra 1 e 10.000. |

Le condizioni di filtro sono sempre combinate in AND. I valori devono seguire la forma attesa dall'operatore: gli elenchi richiedono un array tra uno e 200 valori, gli intervalli richiedono esattamente due valori. `like` è ammesso solo su colonne di testo; `is_null` e `is_not_null` non richiedono valore.

### Panoramica

Get su `/api/dataoverview` restituisce le aree di dati e le etichette dei campi. Le colonne binarie sono escluse e i nomi duplicati vengono deduplicati. Nessun nome tecnico del database viene esposto.

### Descrizioni di tabelle e campi

Post su `/api/fielddescription` riceve una lista di nomi logici (`{ "names": ["orders", "orders.freight"] }`). Restituisce per ogni nome l'etichetta della tabella, l'eventuale etichetta del campo, la descrizione e le note. Vengono considerati al massimo i primi 20 nomi; un nome inesistente o una colonna binaria compaiono con `found` a `false`. Se la lista è vuota la risposta è 400.

### Lookup

Get su `/api/lookup` elenca i campi categorici con la relativa modalità di gestione.

Get su `/api/lookup/{tabella}/{campo}` cerca valori per un campo, con i parametri opzionali `q` (testo da cercare) e `limit` (predefinito 20, massimo 100). I parametri nel percorso usano nomi logici. Se la coppia non è un campo di lookup, la risposta è di tipo non trovato con un messaggio che rimanda all'elenco.

Il percorso corretto è singolare: `/api/lookup`. Il commento e il messaggio di errore del controller citano ancora la forma plurale (`/api/lookups`), ma non corrispondono alla rotta effettiva.

## Errori

| Situazione | Stato | Comportamento |
|---|---|---|
| Corpo della richiesta non valido | 400 | Messaggio dell'eccezione o errore di binding. |
| Lista di nomi vuota in `/api/fielddescription` | 400 | Messaggio "Indica almeno un nome." |
| Campo di lookup inesistente | 404 | Messaggio che rimanda all'elenco. |
| Tabella o campo inesistente | 400 | Messaggio con le alternative disponibili. |
| Operatore non ammesso | 400 | Messaggio dell'eccezione. |
| Errore PostgreSQL su colonne o dati | 400 | Messaggio del database. |
| Provider primario sovraccarico | 503 | Invito a riprovare. |
| Servizio esterno non raggiungibile | 502 | Messaggio generico. |
| Errore non previsto | 500 | Messaggio generico, dettaglio nel log. |
| Richiesta annullata dal client | nessuna | Solo log informativo. |

La mappatura completa è descritta in `03-llm-e-fallback.md`. Il formato `{ success: false, error: ... }` è prodotto dal middleware; gli errori di model binding e la lista vuota di `/api/fielddescription` possono avere una forma diversa (ProblemDetails o stringa JSON).

## Endpoint rimossi

| Endpoint | Motivo |
|---|---|
| `/api/reports/logical` | Traduceva due volte la richiesta e restituiva 400. |
| `/api/reports/translate` | Serviva solo a ispezionare la traduzione senza eseguire la query. |

## Verifica

Le prove manuali sull'endpoint di chat hanno restituito 200 per una domanda di panoramica e per domande di report, compresi i filtri su anno e mese.
