# Architettura

## Scopo

Descrivere i confini dell'applicazione e il percorso di una richiesta, dalla domanda in linguaggio naturale fino alle righe del report.

## Contesto

Il progetto deve permettere a un utente di chiedere statistiche sui dati Northwind senza conoscere nomi di tabelle, colonne o SQL. Deve anche evitare che un modello generi query arbitrarie sul database.

## Soluzione scelta

L'applicazione è divisa in due sottosistemi. Il sottosistema `ToolCalling` interpreta la domanda e produce una richiesta strutturata; il sottosistema `Report` traduce, valida ed esegue quella richiesta. Il modello può solo scegliere un tool e compilarne i parametri.

L'output del database non viene mai passato al modello. Ogni tool interrompe il ciclo di function calling dopo aver salvato la risposta, quindi i dati non aumentano il consumo di token e non vengono reinterpretati dal LLM.

## Alternative scartate

| Alternativa | Motivo dello scarto |
|---|---|
| Chiedere al modello di scrivere SQL | Rischio di query non validate, injection e nomi di colonna inventati. |
| Inviare al modello le righe lette dal database | Costo in token e possibilità che il modello alteri i risultati. |
| Mantenere endpoint di sola ispezione della traduzione | Non servivano al flusso reale e sono stati rimossi. |

## Componenti

| File o cartella | Responsabilità |
|---|---|
| `Controllers/` | Espone gli endpoint HTTP senza contenere logica di business. |
| `ToolCalling/ToolCatalog.cs` | Nomi, descrizioni e tipi di risposta dei tool. |
| `ToolCalling/PipelinePrompt.cs` | Testo del prompt di sistema e regole per il modello. |
| `ToolCalling/Services/AskService.cs` | Coordina modello e handler, costruisce i messaggi e restituisce la risposta. |
| `ToolCalling/Tools/` | Un handler per tool, con contratti condivisi e testi fissi delle risposte. |
| `ToolCalling/Services/FallbackChatClient.cs` | Usa il provider di riserva solo per guasti del primario. |
| `Report/Mapping/SchemaMap.cs` | Mappa nomi logici, nomi del database ed etichette. |
| `Report/Mapping/RequestTranslator.cs` | Valida e traduce la pipeline in ingresso. |
| `Report/Mapping/ResultTranslator.cs` | Ritraduce le colonne del risultato. |
| `Report/Services/PipelineReportingService.cs` | Orchestratore della generazione e dell'esecuzione SQL. |
| `Report/Services/Stages/` | Stadi che costruiscono le CTE della pipeline. |
| `Report/Services/QueryContext.cs` e `Sql.cs` | Stato condiviso, quotazione e parametri tipizzati. |
| `Report/Services/LookupService.cs` | Valori categorici e suggerimenti. |
| `Report/Services/DataOverviewService.cs` | Panoramica delle aree di dati. |
| `Report/Services/FieldDescriptionService.cs` | Descrizioni di tabelle e campi da `descriptions.json`. |
| `Middleware/ErrorHandlerMiddleware.cs` | Traduce le eccezioni in risposte HTTP. |
| `Program.cs` | Registra provider, servizi, handler dei tool, CORS, OpenAPI e middleware. |
| `northwind_map.json`, `northwind_graph.json`, `northwind_lookups.json` | Metadati del database usati dal backend. |
| `descriptions.json` | Descrizioni e note di tabelle e campi per il tool `describe_fields`. |
| `northwind_llm.json` | Catalogo semplificato consegnato al modello. |

## Flusso

| Passo | Azione | Gestione dell'errore |
|---|---|---|
| Richiesta | Il controller riceve domanda e contesto opzionale. | Un corpo non valido viene rifiutato dal binding di ASP.NET. |
| Interpretazione | `AskService` invia prompt, contesto e domanda al client di chat. | Un guasto del provider può attivare il fallback. |
| Scelta tool | Il modello sceglie tra report, panoramica, descrizione di campi, spiegazione di un report precedente e domanda fuori ambito. | Se nessun tool risponde, si restituisce una richiesta di chiarimenti. |
| Traduzione | `RequestTranslator` verifica tabelle, campi, operatori e alias. | L'errore torna al modello per un secondo tentativo. |
| Generazione SQL | Gli stadi producono CTE in ordine vincolato. | Ogni stadio può usare solo colonne degli stadi precedenti. |
| Esecuzione | La query usa sempre parametri tipizzati. | Gli errori PostgreSQL vengono mappati dal middleware. |
| Risposta | Per i report `ResultTranslator` applica etichette leggibili; gli altri tool restituiscono i propri dati. Il ciclo si ferma. | Conflitti di etichetta vengono risolti con tabella o suffisso. |

## Verifica

Le prove sull'endpoint di chat hanno restituito 200 sia per la panoramica sia per i report, con il filtro intervallo corretto dopo il tentativo di correzione.

## Limiti

Il retry del modello resta possibile perché lo schema generato per il valore dei filtri non impone un array. Catalogo, mappa e descrizioni sono file distinti e devono restare allineati. Le credenziali non dovrebbero essere versionate: nel repository i valori sono vuoti e vanno forniti tramite user-secrets o variabili d'ambiente.
