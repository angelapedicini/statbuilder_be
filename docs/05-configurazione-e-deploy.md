# Configurazione e deploy

## Scopo

Indicare quali valori di configurazione sono necessari, dove vengono letti e come pubblicare l'applicazione senza includere i test nell'artifact.

## Contesto

L'applicazione dipende da un database PostgreSQL, da due provider di chat e da quattro file JSON di metadati. L'avvio deve interrompersi se manca una dipendenza essenziale, invece di produrre errori ambigui durante una richiesta.

## Chiavi di configurazione

| Chiave | Stato | Uso |
|---|---|---|
| `ConnectionStrings:Northwind` | necessaria | Connessione al database Northwind. |
| `Llm:Primary:ApiKey` | necessaria | Credenziale del provider principale. |
| `Llm:Primary:Model` | necessaria | Modello del provider principale. |
| `Llm:Fallback:ApiKey` | necessaria | Credenziale del provider di riserva. |
| `Llm:Fallback:Model` | necessaria | Modello del provider di riserva. |
| `Llm:Fallback:Endpoint` | necessario | Endpoint del provider di riserva. |
| `Cors:AllowedOrigins` | consigliata | Origini autorizzate per il frontend; se assente non viene ammessa alcuna origine. |
| `Llm:Primary:Provider` | non letto | Valore descrittivo presente nel file. |
| `Llm:Fallback:Provider` | non letto | Valore descrittivo presente nel file. |
| `Llm:Primary:BaseUrl` | non letto | Endpoint OpenAI-compatible, non usato dal client nativo. |
| `Llm:Primary:ReasoningEffort` | non letto | Valore descrittivo presente nel file. |
| `Llm:MaxTokens` | non letto | Valore descrittivo presente nel file. |

Le chiavi necessarie sono lette all'avvio. Se una chiave è assente (null), l'applicazione si ferma con un messaggio che indica quale valore manca. Un valore vuoto (`""`) non viene bloccato all'avvio: l'errore può comparire solo alla prima chiamata che usa quel valore.

## Percorsi dei file

| File | Dove viene letto | Perché |
|---|---|---|
| `northwind_map.json` | Cartella di esecuzione dell'applicazione | Traduzione logico → database. |
| `northwind_lookups.json` | Cartella di esecuzione dell'applicazione | Modalità dei campi categorici. |
| `northwind_graph.json` | Cartella di esecuzione dell'applicazione | Relazioni tra tabelle per i join. |
| `descriptions.json` | Cartella di esecuzione dell'applicazione | Descrizioni e note di tabelle e campi. |
| `northwind_llm.json` | Cartella radice del contenuto | Catalogo semplificato inviato al modello. |

I primi quattro devono essere presenti nell'output della pubblicazione. Il catalogo del modello viene letto dalla radice del contenuto dell'applicazione.

## Segreti

Nel repository le credenziali e la stringa di connessione sono vuote (`appsettings.json`); il progetto ha un `UserSecretsId`. I valori vanno forniti in uno di questi modi:

- user-secrets durante lo sviluppo;
- variabili d'ambiente configurate nella piattaforma di deploy.

Con la configurazione standard di .NET, una chiave annidata come quella del provider principale viene espressa nelle variabili d'ambiente con il doppio underscore (`__`) come separatore di livello, per esempio `Llm__Primary__ApiKey`. Lo stesso vale per la stringa di connessione. Le chiavi non vanno inserite nei file versionati.

## Avvio locale

L'avvio richiede un PostgreSQL raggiungibile con lo schema Northwind già creato. Il comando locale è `dotnet run --project StatBuilder_be/StatBuilder_be.csproj`. In sviluppo sono disponibili OpenAPI e il binding CORS per le origini configurate in `Cors:AllowedOrigins` (valore predefinito `http://localhost:5173`).

All'avvio viene anche eseguito il riscaldamento della cache dei lookup a bassa cardinalità. Se un caricamento fallisce, la voce viene rimossa e potrà essere ritentata in modo lazy.

## Pubblicazione su Render

| Aspetto | Indicazione |
|---|---|
| Repository | Quello sorgente, non una repository separata con solo artifact già buildati. |
| Build command | Puntare esplicitamente al progetto web, per esempio sul file `StatBuilder_be.csproj`. |
| Test | Progetto separato `StatBuilder_be.Tests`, eseguito con `dotnet test`, non incluso nella publish. |
| Artifact | Solo l'output della publish del progetto web. |
| Variabili | Inserire nel pannello della piattaforma, non nei file versionati. |
| Database | PostgreSQL raggiungibile dall'ambiente di Render. |

Il progetto di test `StatBuilder_be.Tests` è nella solution, quindi un comando di publish generico senza percorso potrebbe non sapere quale progetto scegliere. Per questo il build command deve indicare il progetto dell'applicazione. I file sorgente dei test restano nel repository, ma le loro assembly non finiscono nella publish se il progetto web non le referenzia. Il `Dockerfile` pubblica solo `StatBuilder_be/StatBuilder_be.csproj` e `.dockerignore` esclude `**/StatBuilder_be.Tests` dal contesto di build.

Nel repository non è configurato un controllo automatico che blocchi il deploy quando i test falliscono: il `Dockerfile` pubblica solo il progetto web e non esegue `dotnet test`, e non è presente una GitHub Action. Per ottenere questo comportamento si può eseguire la suite prima della publish nello stesso comando di build. In alternativa, i test possono essere eseguiti in una GitHub Action e Render può essere configurato per pubblicare solo dopo l'esito positivo dei controlli.

## Rischi operativi

| Rischio | Impatto | Mitigazione |
|---|---|---|
| Piano Groq con limite basso di token | Errore di limite su richieste ravvicinate in fallback. | Tenere Groq come riserva, non come percorso principale. |
| Database non raggiungibile | Report non disponibili. | Verificare la stringa di connessione e la rete della piattaforma. |
| File JSON mancanti nell'output | Avvio interrotto. | Verificare che la publish includa i quattro file di metadati. |
| Cold start della piattaforma | Prima risposta più lenta. | Accettabile per un portfolio; da misurare prima di un uso intensivo. |
