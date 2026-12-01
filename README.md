# StatBuilder_be

Backend ASP.NET Core che trasforma domande scritte in italiano in report sui dati Northwind. Il modello non scrive SQL: sceglie tra costruire una richiesta di report oppure mostrare la panoramica dei dati disponibili. Il backend valida la richiesta, genera SQL parametrizzato, esegue la query e restituisce righe già tradotte in etichette leggibili.

## Perché è interessante

- La frontiera tra linguaggio naturale e database è esplicita: il modello compila una pipeline, non una stringa SQL.
- Ogni report passa da traduzione, validazione, stadi ordinati e parametri tipizzati.
- Il client di chat ha un fallback verso un secondo provider, attivo solo per guasti di servizio.
- I dati letti dal database non tornano al modello, quindi non consumano token e non possono essere riscritti dal LLM.

## Stack

| Area | Tecnologia |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Modello primario | Gemini tramite Google.GenAI |
| Fallback | Groq tramite client OpenAI-compatible |
| Astrazione chat | Microsoft.Extensions.AI |
| Database | PostgreSQL con Npgsql |
| Documentazione API | OpenAPI in ambiente di sviluppo |
| Deploy | Render |

## Come funziona

| Passo | Azione |
|---|---|
| 1 | L'utente invia una domanda all'endpoint di chat. |
| 2 | Il servizio costruisce prompt, contesto dei report precedenti e domanda corrente. |
| 3 | Il modello chiama uno dei due tool disponibili. |
| 4 | Per un report, la pipeline viene tradotta e validata. |
| 5 | Gli stadi generano CTE PostgreSQL in sequenza. |
| 6 | La query viene eseguita con parametri, non con testo interpolato. |
| 7 | Le colonne del risultato diventano etichette leggibili. |
| 8 | Il ciclo di function calling si ferma: la risposta torna al frontend. |

## API principali

| Metodo | Endpoint | Funzione |
|---|---|---|
| POST | `/api/ask` | Domanda in linguaggio naturale; può produrre un report o una panoramica. |
| POST | `/api/reports/pipeline` | Esegue direttamente una pipeline scritta con nomi logici. |
| GET | `/api/dataoverview` | Aree di dati ed etichette dei campi per la UI. |
| GET | `/api/lookup` | Campi di lookup disponibili. |
| GET | `/api/lookup/{tabella}/{campo}` | Ricerca di valori per un campo categorico. |

Gli endpoint di test `/api/reports/logical` e `/api/reports/translate` sono stati rimossi.

## Avvio

L'applicazione richiede un PostgreSQL con lo schema Northwind e le chiavi dei due provider configurate. Se una chiave necessaria manca, l'avvio si interrompe con un errore esplicito. Il comando di avvio locale è `dotnet run --project StatBuilder_be/StatBuilder_be.csproj`. Il frontend locale autorizzato da CORS è `http://localhost:5173`.

I dettagli delle chiavi, dei percorsi dei file e della pubblicazione su Render sono in `docs/05-configurazione-e-deploy.md`.

## Documentazione

| Documento | Contenuto |
|---|---|
| `docs/01-architettura.md` | Architettura generale e confini tra i sottosistemi. |
| `docs/02-pipeline-report.md` | Traduzione, validazione, stadi SQL e risultati. |
| `docs/03-llm-e-fallback.md` | Prompt, tool, retry e fallback tra provider. |
| `docs/04-api.md` | Contratti degli endpoint e forma delle risposte. |
| `docs/05-configurazione-e-deploy.md` | Configurazione, segreti e pubblicazione. |
| `docs/06-test.md` | Piano dei test, non ancora implementati. |
| `docs/07-decisioni-e-limiti.md` | Scelte architetturali e limiti noti. |

## Risultati misurati

| Misura | Valore |
|---|---|
| Catalogo LLM prima della minificazione | 24.183 byte |
| Catalogo LLM dopo la minificazione | 10.428 byte |
| Token di sistema prima | 6.316 per richiesta |
| Token di sistema dopo | 3.368 per richiesta |
| Risparmio | 2.948 token, pari al 46,7% |
| Struttura del catalogo | 14 tabelle, 90 campi, 29 operazioni |
| Build finale | 0 errori, 0 avvisi |
| Verifica endpoint chat | 200 per panoramica e per report |

## Limiti noti

- Il modello può ancora sbagliare il primo tentativo sui filtri intervallo; `AskService` rimanda l'errore al modello e riprova una volta.
- Le credenziali sono ancora presenti nei file di configurazione e andrebbero spostate in variabili d'ambiente o user-secrets.
- L'account Groq configurato ha un limite basso di token al minuto, adatto al fallback ma non a un uso intensivo.
- La cache dei lookup è in memoria e viene riscaldata all'avvio.
- Il commento nel controller dei lookup cita ancora la forma plurale del percorso, mentre la rotta effettiva è singolare.
