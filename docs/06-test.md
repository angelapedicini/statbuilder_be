# Test

## Scopo

Descrivere cosa verifica realmente la suite di test, perché sono stati scelti proprio quei componenti e quali parti dell'applicazione restano scoperte. Questo documento fotografa lo stato attuale del progetto: non è un piano di test futuri.

## Stato attuale

Il progetto `StatBuilder_be.Tests` è presente nella solution `StatBuilder_be.slnx`, usa xUnit e ha come target `net10.0`. Contiene 7 file di test, per un totale di 89 metodi `Fact`/`Theory` che producono 100 casi eseguiti. L'ultima esecuzione di `dotnet test` riporta 100 superati, 0 falliti.

Il progetto di test referenzia il progetto web `StatBuilder_be`. Il progetto web non referenzia i test e non li include nella pubblicazione: espone solo alcuni tipi interni al progetto di test tramite `InternalsVisibleTo`.

Tutti i test girano in memoria: non aprono connessioni al database, non chiamano provider LLM e non richiedono rete. È una scelta voluta, spiegata nella sezione “Perché questi file”.

## Esecuzione

```powershell
dotnet test StatBuilder_be.Tests/StatBuilder_be.Tests.csproj
```

Il `Dockerfile` pubblica solo il progetto web e non esegue `dotnet test`, quindi oggi un test fallito non blocca il deploy. I dettagli sono in `05-configurazione-e-deploy.md`.

## Copertura reale

| File | Componente verificato | Casi |
|---|---|---|
| `SqlTests.cs` | `Report/Services/Sql.cs` | 25 |
| `SchemaGraphTests.cs` | `Report/Models/SchemaGraph.cs` | 7 |
| `JoinStageTests.cs` | `Report/Services/Stages/JoinStage.cs` | 7 |
| `CalcStageTests.cs` | `Report/Services/Stages/CalcStage.cs` | 14 |
| `FilterStageTests.cs` | `Report/Services/Stages/FilterStage.cs` | 15 |
| `GroupStageTests.cs` | `Report/Services/Stages/GroupStage.cs` | 11 |
| `RequestTranslatorTests.cs` | `Report/Mapping/RequestTranslator.cs` | 21 |

## Cosa verifica ogni file

### `SqlTests.cs`

Verifica le funzioni di supporto usate da tutti gli stadi della pipeline:

- `Q` raddoppia le virgolette doppie negli identificatori SQL.
- `Normalize` trasforma `tabella.campo` in `tabella__campo` e rimuove gli spazi.
- `ValidAlias` accetta un alias sicuro (`totale_1`) e rifiuta maiuscole, trattini, cifre iniziali e spazi.
- `RequireColumn` restituisce il nome normalizzato di una colonna selezionata e rifiuta una colonna assente.
- `Categorize` mappa i tipi PostgreSQL nelle categorie `number`, `date`, `bool`, `text`.
- `ToParam` costruisce parametri tipizzati per numero, data, booleano e testo, con il corretto `NpgsqlDbType`.
- `ToParam` rifiuta i tipi incoerenti, ad esempio un testo passato a una colonna numerica o un numero passato a una colonna testuale.

**Perché è stato testato:** è il livello più basso e condiviso. Un errore qui si propaga a ogni stadio della pipeline; testarlo una volta copre quoting, normalizzazione, categorie di tipo e parametrizzazione per tutti.

### `SchemaGraphTests.cs`

Verifica il calcolo del percorso più breve tra tabelle:

- un arco diretto restituisce un solo arco;
- due salti restituiscono gli archi nell'ordine corretto;
- la direzione inversa dell'arco viene comunque trovata;
- le self-reference (`employees` → `employees`) vengono ignorate;
- l'assenza di percorso genera un errore esplicito;
- la stessa tabella come partenza e arrivo restituisce una lista vuota;
- `HasTable` distingue tabelle presenti e assenti.

**Perché è stato testato:** è un algoritmo su un grafo in memoria. Determina quali join aggiungere; un errore produce join mancanti o errati, difficili da notare nei risultati. Non richiede database né altri servizi.

### `JoinStageTests.cs`

Verifica il primo stadio della pipeline, che costruisce `FROM` e `JOIN`:

- un join diretto genera `LEFT JOIN` con alias di tabella;
- un percorso multi-hop aggiunge tutti i join intermedi;
- una tabella sconosciuta genera errore;
- una tabella senza campi genera errore;
- una colonna sconosciuta genera errore;
- una pipeline senza tabelle genera errore;
- un campo richiesto due volte viene aggiunto una sola volta.

**Perché è stato testato:** traduce le tabelle scelte in SQL di partenza e dipende da `SchemaGraph` e dai tipi di colonna. Usa un grafo e un contesto costruiti a mano, quindi resta veloce e indipendente dal database.

### `CalcStageTests.cs`

Verifica i calcoli riga per riga:

- una somma tra colonna e costante crea l'alias, il parametro e il tipo corretto;
- la divisione avvolge il divisore in `NULLIF(..., 0)`;
- una sottrazione con tre argomenti o una somma con un solo argomento generano errore;
- `round` senza cifre usa due decimali e cifre non valide generano errore;
- `year` estrae un intero e `year_month` restituisce testo;
- un'operazione sulle date applicata a un numero genera errore;
- un operatore sconosciuto genera errore;
- l'aritmetica su una colonna non numerica genera errore;
- un alias non sicuro o duplicato genera errore;
- uno stadio senza CTE precedente genera errore.

**Perché è stato testato:** genera espressioni SQL e contiene molte regole deterministiche su arità, tipi e alias. Sono proprio le regole che, se sbagliate, producono risultati errati o SQL non valido.

### `FilterStageTests.cs`

Verifica la generazione del `WHERE`:

- un confronto usa un parametro tipizzato;
- `like` su testo diventa `ILIKE`; su un numero genera errore;
- `in` crea un parametro per ogni valore, rifiuta un array vuoto e rifiuta più di 200 valori;
- `between` usa due parametri e rifiuta un numero di valori diverso da due;
- `is_null` e `is_not_null` non aggiungono parametri;
- un operatore sconosciuto o un confronto senza valore genera errore;
- una colonna sconosciuta genera errore;
- più filtri vengono uniti con `AND`;
- uno stadio senza CTE precedente genera errore.

**Perché è stato testato:** è il punto in cui una richiesta costruita dal modello diventa condizioni SQL. Parametrizzazione e limiti (200 valori, intervallo di due valori) sono regole di sicurezza e correttezza che vanno bloccate con test deterministici.

### `GroupStageTests.cs`

Verifica raggruppamento e aggregazioni:

- `GROUP BY` più `SUM` aggiorna colonne e tipi;
- `count(*)` senza alias usa l'alias predefinito `count_all`;
- `count_distinct` genera `COUNT(DISTINCT ...)`;
- `min` su testo mantiene il tipo testuale;
- `sum` su testo e `sum` con `*` generano errore;
- un'aggregazione sconosciuta genera errore;
- un raggruppamento vuoto genera errore;
- una colonna sconosciuta genera errore;
- un alias duplicato genera errore;
- uno stadio senza CTE precedente genera errore.

**Perché è stato testato:** applica regole di tipo e unicità degli alias che il modello può facilmente violare. La verifica è deterministica e non richiede dati reali.

### `RequestTranslatorTests.cs`

Verifica il confine tra la richiesta del modello e i nomi del database:

- tabelle e campi logici vengono tradotti nei nomi del database;
- tabella sconosciuta, campo sconosciuto e richiesta senza tabelle generano errore;
- i calcoli traducono operazione e argomenti;
- un calcolo senza alias, con operatore sconosciuto, che usa se stesso o un campo non selezionato genera errore;
- i filtri traducono colonna e operatore; un operatore sconosciuto o un campo non selezionato genera errore;
- i raggruppamenti traducono `by` e aggregazioni; `count(*)` mantiene l'asterisco; aggregazione sconosciuta o alias mancante generano errore;
- l'ordinamento traduce colonna e direzione; una direzione sconosciuta genera errore;
- un `PostCalc` può usare un alias del calcolo precedente;
- un `PostFilter` può usare un alias di aggregazione;
- un filtro tradotto prima del raggruppamento non può usare un alias di aggregazione.

**Perché è stato testato:** è il punto in cui tutto può andare storto. Il modello produce JSON con nomi logici; il traduttore deve validarli e convertirli senza database. I test usano una mappa minima in memoria e un `LookupService` con stringa di connessione fittizia: poiché nessun campo di lookup viene usato, la connessione non viene mai aperta. Questo permette di coprire la logica di traduzione e l'ordine degli stadi senza infrastruttura.

## Perché questi file

La suite non copre tutto il progetto. La scelta segue quattro criteri:

1. **Rischio per la correttezza dei dati.** Gli stadi della pipeline e il traduttore decidono quali dati leggere, come filtrarli e come aggregarli. Un errore qui produce report sbagliati in silenzio, senza un'eccezione visibile.
2. **Assenza di dipendenze esterne.** `Sql`, `SchemaGraph` e gli stadi lavorano su strutture in memoria. I test sono veloci, ripetibili e funzionano su qualsiasi macchina senza database né chiavi API.
3. **Effetto moltiplicatore.** `Sql` e `SchemaGraph` sono usati da più stadi: coprirli una volta aumenta la copertura indiretta di tutta la pipeline.
4. **Confini stabili.** `RequestTranslator` è il confine tra output del modello e nomi del database. È la parte che deve essere verificata in modo indipendente dal provider LLM, perché è il backend a garantire che i nomi siano validi.

I controller, i servizi che parlano con il database e il client LLM non sono stati scelti perché richiedono infrastruttura o mock e perché contengono poca logica propria rispetto alle regole già coperte.

## Cosa non è coperto

| Componente | Perché non è testato | Come si potrebbe coprire |
|---|---|---|
| `ResultTranslator` | È deterministico e testabile, ma oggi non ha test. | Unit test con una mappa e righe di risultato finte; è il candidato più semplice. |
| `LookupService` | Richiede PostgreSQL per interrogare i valori di lookup. | Test di integrazione con un database di prova; oggi è istanziato nei test del traduttore ma senza lookup reali. |
| `FieldDescriptionService` e `DataOverviewService` | Trasformazioni in memoria, senza test dedicati. | Unit test sui JSON di metadati già presenti nel repository. |
| `AskService` | Richiede un `IChatClient` finto e la gestione del ciclo di function calling. | Fake di `IChatClient` e dei tool; verifica di scelta del tool, retry e limite di contesto. |
| `FallbackChatClient` | Richiede di simulare guasti di servizio e risposte del provider. | Fake dei due client; verifica del passaggio al provider di riserva solo sui guasti previsti. |
| `PipelineReportingService` e controller | Sono orchestrazione e accesso al database. | Test di integrazione sull'endpoint `/api/reports/pipeline` con database di prova. |
| Middleware errori | Mappa le eccezioni negli stati HTTP. | Test mirati sul middleware con eccezioni simulate. |
| Query su PostgreSQL reale | Dipende dall'ambiente e dai dati. | Suite di integrazione separata da quella rapida. |

## Regola di manutenzione

Ogni modifica a traduzione, stadi, `Sql` o `SchemaGraph` deve portare con sé un test nuovo o l'aggiornamento di un test esistente. Quando si aggiunge un comportamento in un componente oggi non coperto, conviene aggiungere il test nello stesso passaggio: è il modo più semplice per evitare che documentazione e comportamento reale divergano.
