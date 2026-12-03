# StatBuilder_be

Backend ASP.NET Core che trasforma domande scritte in italiano in report sui dati Northwind. Il modello non scrive SQL: sceglie tra costruire una richiesta di report, mostrare la panoramica dei dati disponibili, descrivere tabelle o campi, spiegare un report già eseguito oppure dichiarare che la domanda è fuori ambito. Il backend valida la richiesta, genera SQL parametrizzato, esegue la query e restituisce righe già tradotte in etichette leggibili.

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
| 3 | Il modello chiama uno dei cinque tool disponibili. |
| 4 | Per un report, la pipeline viene tradotta e validata. |
| 5 | Gli stadi generano CTE PostgreSQL in sequenza. |
| 6 | La query viene eseguita con parametri, non con testo interpolato. |
| 7 | Le colonne del risultato diventano etichette leggibili. |
| 8 | Il ciclo di function calling si ferma: la risposta torna al frontend. |

## API principali

| Metodo | Endpoint | Funzione |
|---|---|---|
| POST | `/api/ask` | Domanda in linguaggio naturale; può produrre un report, una panoramica, descrizioni, una spiegazione o una risposta fuori ambito. |
| POST | `/api/reports/pipeline` | Esegue direttamente una pipeline scritta con nomi logici. |
| GET | `/api/dataoverview` | Aree di dati ed etichette dei campi per la UI. |
| POST | `/api/fielddescription` | Descrizioni di tabelle e campi, dati i nomi logici. |
| GET | `/api/lookup` | Campi di lookup disponibili. |
| GET | `/api/lookup/{tabella}/{campo}` | Ricerca di valori per un campo categorico. |

Gli endpoint di test `/api/reports/logical` e `/api/reports/translate` sono stati rimossi.

## Avvio

L'applicazione richiede un PostgreSQL con lo schema Northwind e le chiavi dei due provider configurate. Se una chiave necessaria manca (null), l'avvio si interrompe con un errore esplicito; un valore vuoto non viene bloccato all'avvio. Il comando di avvio locale è `dotnet run --project StatBuilder_be/StatBuilder_be.csproj`. Le origini autorizzate da CORS si leggono da `Cors:AllowedOrigins`; il valore predefinito è `http://localhost:5173`.

I dettagli delle chiavi, dei percorsi dei file e della pubblicazione su Render sono in `docs/05-configurazione-e-deploy.md`.

## Documentazione

| Documento | Contenuto |
|---|---|
| `docs/01-architettura.md` | Architettura generale e confini tra i sottosistemi. |
| `docs/02-pipeline-report.md` | Traduzione, validazione, stadi SQL e risultati. |
| `docs/03-llm-e-fallback.md` | Prompt, tool, retry e fallback tra provider. |
| `docs/04-api.md` | Contratti degli endpoint e forma delle risposte. |
| `docs/05-configurazione-e-deploy.md` | Configurazione, segreti e pubblicazione. |
| `docs/06-test.md` | Test automatici: cosa coprono, come eseguirli, cosa manca. |
| `docs/07-decisioni-e-limiti.md` | Scelte architetturali e limiti noti. |

## Risultati misurati

| Misura | Valore |
|---|---|
| Catalogo LLM | 17.894 byte |
| Struttura del catalogo | 14 tabelle, 90 campi, 29 operazioni |
| Verifica endpoint chat | 200 per panoramica e per report |
| Test automatici | 100 casi superati |

## Limiti noti

- Il modello può ancora sbagliare il primo tentativo sui filtri intervallo; il tool di report rimanda l'errore al modello e riprova una volta.
- Le credenziali e la stringa di connessione sono vuote nel repository; vanno fornite tramite user-secrets o variabili d'ambiente e ruotate periodicamente.
- L'account Groq configurato ha un limite basso di token al minuto, adatto al fallback ma non a un uso intensivo.
- La cache dei lookup è in memoria e viene riscaldata all'avvio.
- Il commento e il messaggio di errore del controller dei lookup citano ancora la forma plurale del percorso, mentre la rotta effettiva è singolare (`/api/lookup`).
- `descriptions.json` deve restare allineato a mappa e catalogo: un nome logico assente o rinominato produce descrizioni non trovate.
