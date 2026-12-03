# Test

## Scopo

Definire dove conviene scrivere i test e cosa coprire prioritariamente.

## Stato attuale

Al momento non esiste un progetto di test nella solution. La documentazione seguente è quindi un piano, non la descrizione di test già presenti. Le verifiche fin qui riportate sono state manuali sull'endpoint di chat.

## Dove metterli

I test vanno nella stessa repository del codice, in un progetto separato non referenziato dall'applicazione web. Si lavora su un branch dedicato e poi si unisce al branch principale: se restassero su un branch parallelo, non verrebbero eseguiti e si disallineerebbero dal codice.

Il progetto web continua a essere l'unico target della publish usata da Render. I test restano sorgente e vengono eseguiti in fase di integrazione continua, non distribuiti.

## Priorità alta

| Parte | Cosa verificare | Perché |
|---|---|---|
| `RequestTranslator` | Nomi logici, alias, tipi, campi selezionati, lookup ed errori con alternative. | È il punto dove tutto può andare storto e non richiede database. |
| `FilterStage` | Confronti, testo, elenchi tra uno e 200 valori, intervalli di due valori, nullità. | Il caso del valore scalare al posto dell'array è nato qui. |
| `CalcStage` e `GroupStage` | Alias duplicati, tipi, argomenti, asterisco solo per `count`, somma e media numeriche. | Generano SQL e hanno molte regole deterministiche. |
| `ResultTranslator` | Conflitti di etichetta, confronto case-insensitive, alias invariati. | Facile da coprire e ad alto rendimento. |
| `SchemaGraph` e `Sql` | Ricerca del percorso più breve, archi self-reference, quotazione, parametrizzazione. | Funzioni isolate e deterministiche. |
| `LookupService` | Valore canonico, ricerca per sottostringa, suggerimenti e caratteri jolly. | Logica autonoma, senza dipendenze esterne. |
| `FieldDescriptionService` | Nomi trovati e non trovati, etichette, colonne binarie, limite di 20 nomi. | Logica deterministica basata su `descriptions.json` e sulla mappa. |

## Priorità media

| Parte | Cosa verificare |
|---|---|
| `AskService` | Scelta del tool, retry, termine del ciclo, tipi di risposta, limite di contesto. |
| `FallbackChatClient` | Fallback su guasti di servizio e assenza di fallback su errori di validazione o cancellazione. |
| Middleware errori | Mappatura delle eccezioni negli stati HTTP previsti. |

Per `AskService` e il client con fallback serve un client di chat finto, quindi un po' più di infrastruttura rispetto ai test di logica pura.

## Priorità bassa

| Parte | Cosa verificare |
|---|---|
| Controller | Smoke test degli endpoint, utili ma con poca logica interna. |
| Integrazione PostgreSQL | Esecuzione reale delle query, utilissima ma legata all'ambiente. |

I test di integrazione con il database reale andrebbero tenuti separati da quelli rapidi, così la corsa normale resta veloce e indipendente dall'ambiente.

## Casi che vale la pena fissare subito

| Caso | Risultato atteso |
|---|---|
| Tabella inesistente | Errore con elenco delle tabelle disponibili. |
| Campo non selezionato | Riferimento rifiutato. |
| Alias di aggregazione usato nello stesso stadio | Riferimento rifiutato. |
| Filtro intervallo con un solo valore | Errore esplicito. |
| Filtro elenco vuoto o oltre 200 valori | Errore esplicito. |
| Operatore simile su colonna non testuale | Errore esplicito. |
| Due colonne con la stessa etichetta | Etichetta differenziata dalla tabella. |
| Domanda sui dati disponibili | Risposta di tipo panoramica senza eseguire query. |
| Domanda sul significato di un campo | Risposta `fieldDescriptions` con le descrizioni trovate. |
| Descrizione richiesta per nomi inesistenti | `clarification` se nessun nome è trovato. |
| Spiegazione senza report precedenti | `clarification`. |
| Domanda fuori ambito | `outOfScope` con testo fisso. |
| Report non valido due volte | Risposta di chiarimenti. |
| Guasto di connessione del primario | Client di riserva usato. |
| Errore di validazione della pipeline | Nessun passaggio al client di riserva. |

## Esecuzione

Quando il progetto esisterà, la suite verrà lanciata con il comando di test dell'SDK, puntando al progetto di test. In integrazione continua il passaggio di test dovrebbe precedere il merge; Render continuerà a pubblicare solo il progetto web.

## Regola di manutenzione

Ogni modifica a traduzione, stadi o gestione del fallback deve portare con sé un test o un aggiornamento di un test esistente. È il modo più semplice per evitare che la documentazione e il comportamento reale divergano.
