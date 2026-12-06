# StatBuilder_be

Backend ASP.NET Core di un **costruttore di statistiche con traduttore** per i dati Northwind. L'utente formula una domanda in linguaggio naturale, il modello costruisce una richiesta strutturata e il backend la traduce in una query sicura, la esegue e restituisce un report leggibile.

## Panoramica

### Problema risolto

Costruire manualmente il JSON di una richiesta di report è un'attività complessa: richiede di conoscere il contratto della pipeline, i nomi dei campi, gli operatori disponibili e l'ordine degli stadi. StatBuilder_be affida questa attività a un modello linguistico. L'utente deve solo porre la domanda, senza compilare il payload, e riceve report calcolati in tempo reale su dati sempre aggiornati, letti direttamente dal database al momento della richiesta.

### Il modello non scrive SQL

Il modello non genera query SQL. Produce un JSON conforme all'oggetto `PipelineRequest`, usando nomi logici fittizi definiti nella mappa dello schema. Il backend traduce quei nomi nei nomi reali del database in modo completamente scollegato dal modello, valida la richiesta e la esegue tramite il servizio principale della pipeline, `PipelineReportingService`.

Il modello non conosce e non può modificare i nomi tecnici del database. Allo stesso modo, la UI non riceve nomi tecnici: le colonne del risultato vengono convertite in etichette leggibili prima della risposta.

I file JSON di mappatura e metadati sono inclusi nel repository a scopo esplicativo, perché il progetto usa il database di esempio pubblico Northwind. In un contesto reale con dati riservati non starebbero nel progetto in chiaro: sarebbero conservati fuori dal repository e caricati da un percorso configurabile.

## Il contratto della pipeline

La richiesta che il modello compila è un oggetto `PipelineRequest`:

```csharp
public record PipelineRequest(
    List<TableSelection> Tables,
    List<CalcSpec>? Calcs = null,
    List<FilterSpec>? Filters = null,
    GroupSpec? Group = null,
    List<CalcSpec>? PostCalcs = null,
    List<FilterSpec>? PostFilters = null,
    List<OrderSpec>? OrderBy = null,
    int Limit = 100);
```

Tipi ausiliari:

| Tipo | Contenuto |
|---|---|
| `TableSelection` | Tabella e campi da leggere, espressi con nomi logici. |
| `CalcSpec` | Alias, operatore e argomenti di un calcolo riga per riga. |
| `FilterSpec` | Colonna, operatore e valore di un filtro. |
| `AggSpec` | Funzione di aggregazione, colonna e alias. |
| `GroupSpec` | Colonne di raggruppamento e aggregazioni, entrambe facoltative. |
| `OrderSpec` | Colonna e direzione di ordinamento. |

L'ordine degli stadi è vincolato:

```text
join -> calcs -> filters -> group -> postCalcs -> postFilters -> orderBy -> limit
```

Ogni stadio può referenziare solo colonne e alias prodotti dagli stadi precedenti.

### Nomi logici e traduzione

La pipeline usa tre spazi di nomi distinti, che non vengono mai mescolati:

| Spazio | Esempio | Utilizzato da |
|---|---|---|
| Logico | `orders.orderDate` | Modello e frontend |
| Database | `orders.order_date` | Backend e SQL |
| Etichetta | `Data ordine` | Interfaccia utente |

Il traduttore in ingresso, `RequestTranslator`, verifica che tabelle, campi, operatori e alias esistano e siano coerenti. Per i campi categorici normalizza anche i valori nella forma canonica del database. La traduzione in uscita, affidata a `ResultTranslator`, applica le etichette leggibili alle colonne del risultato.

### Esempio di richiesta

```json
{
  "tables": [
    {
      "table": "orders",
      "fields": ["orderDate", "shipCountry"]
    }
  ],
  "filters": [
    {
      "column": "orders.orderDate",
      "op": "between",
      "value": ["1997-01-01", "1997-12-31"]
    }
  ],
  "group": {
    "by": ["orders.shipCountry"],
    "aggregations": [
      { "func": "count", "column": "*", "alias": "numero_ordini" }
    ]
  },
  "orderBy": [
    { "column": "numero_ordini", "dir": "desc" }
  ],
  "limit": 100
}
```

La pipeline accetta sia il nome tecnico di un'operazione (`between`, `count`, `desc`) sia il corrispondente nome logico (`tra`, `conta`, `decrescente`).

## Flusso di una richiesta

| Fase | Cosa accade |
|---|---|
| 1. Domanda | Il client invia la domanda a `POST /api/ask`, con l'eventuale contesto dei report precedenti. |
| 2. Interpretazione | `AskService` costruisce i messaggi con il prompt di sistema, il catalogo dei dati e la domanda corrente. |
| 3. Scelta del tool | Il modello sceglie una delle funzioni disponibili. Per un report compila `PipelineRequest` e una breve spiegazione. |
| 4. Traduzione | `RequestTranslator` valida la richiesta e converte i nomi logici nei nomi del database. |
| 5. Generazione SQL | `PipelineReportingService` costruisce gli stadi come CTE PostgreSQL, con parametri tipizzati. |
| 6. Esecuzione | La query viene eseguita sul database e le colonne del risultato diventano etichette leggibili. |
| 7. Risposta | Il report torna al frontend. Le righe lette dal database non vengono inviate al modello. |

Se la pipeline non è valida, l'errore viene restituito al modello per un secondo tentativo. Se il secondo tentativo non basta, l'utente riceve una richiesta di chiarimenti.

## API

| Metodo | Endpoint | Funzione |
|---|---|---|
| GET | `/api/ping` | Risveglia l'app (warm-up); non accede a database né modello. |
| POST | `/api/ask` | Domanda in linguaggio naturale; può produrre un report, una panoramica, descrizioni, una spiegazione o una risposta di "fuori ambito" se alla domanda non viene trovato tool per la risposta. |
| POST | `/api/reports/pipeline` | Esegue direttamente una pipeline scritta con nomi logici. |
| GET | `/api/dataoverview` | Aree di dati ed etichette dei campi per la UI. |
| POST | `/api/fielddescription` | Descrizioni di tabelle e campi, dati i nomi logici. |
| GET | `/api/lookup` | Campi di lookup disponibili. |
| GET | `/api/lookup/{tabella}/{campo}` | Ricerca di valori per un campo categorico. |

## Stack

| Area | Tecnologia |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Database | PostgreSQL con Npgsql |
| Modello principale | Gemini tramite Google.GenAI |
| Modello di riserva | Groq tramite client OpenAI-compatible |
| Astrazione chat | Microsoft.Extensions.AI |
| Deploy | Render |

## Avvio

L'applicazione richiede un PostgreSQL con lo schema Northwind e le chiavi dei provider configurate. Se una chiave necessaria manca, l'avvio si interrompe con un errore esplicito.

Il comando di avvio locale è:

```bash
dotnet run --project StatBuilder_be/StatBuilder_be.csproj
```

Le origini autorizzate da CORS si leggono da `Cors:AllowedOrigins`. I dettagli su chiavi, percorsi dei file e pubblicazione sono in `docs/05-configurazione-e-deploy.md`.

## Documentazione

| Documento | Contenuto |
|---|---|
| `docs/01-architettura.md` | Architettura generale e confini tra i sottosistemi. |
| `docs/02-pipeline-report.md` | Traduzione, validazione, stadi SQL e risultati. |
| `docs/03-llm-e-fallback.md` | Prompt, tool, retry e fallback tra provider. |
| `docs/04-api.md` | Contratti degli endpoint e forma delle risposte. |
| `docs/05-configurazione-e-deploy.md` | Configurazione, segreti e pubblicazione. |
| `docs/06-test.md` | Test automatici: copertura, esecuzione e limiti. |
| `docs/07-decisioni-e-limiti.md` | Scelte architetturali e limiti noti. |

## Miglioramenti futuri

- **Calcoli su colonne calcolate**: permettere di applicare nuovi calcoli a colonne già calcolate, con l'eventuale generazione di subquery.
- **Paginazione**: affiancare al limite massimo attuale un sistema di pagine o di offset per esplorare risultati estesi.
- **Pivot lato backend**: trasformare righe in colonne direttamente nel backend, senza demandare la trasformazione al frontend.

## Limiti noti

### Mappe e metadati

I file `northwind_map.json`, `northwind_lookups.json`, `northwind_graph.json`, `northwind_llm.json` e `descriptions.json` sono statici, caricati all'avvio e mantenuti manualmente. Devono restare allineati tra loro: l'aggiunta o la rinomina di una tabella o di un campo richiede l'aggiornamento coordinato di tutti i file coinvolti. Un disallineamento può produrre errori di traduzione, descrizioni mancanti o un catalogo non coerente con lo schema reale.

La presenza di questi file in chiaro nel repository è legata al carattere dimostrativo del progetto e all'uso del database pubblico Northwind. In produzione, con dati riservati, i file andrebbero esclusi dal repository e caricati da una posizione configurabile.
