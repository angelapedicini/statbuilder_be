# Decisioni e limiti

## Scopo

Raccogliere le scelte architetturali già fatte e i limiti noti, con il contesto necessario a capirle.

## Decisioni

| Decisione | Contesto | Scelta | Alternativa scartata |
|---|---|---|---|
| Il modello non scrive SQL | Un LLM può generare query non valide o non sicure. | Il modello compila una pipeline strutturata; il backend genera il SQL. | Chiedere al modello la query diretta. |
| I dati non tornano al modello | Le righe lette consumerebbero token e potrebbero essere alterate. | I tool fermano il ciclo dopo aver salvato la risposta. | Passare il risultato al modello per scrivere la risposta finale. |
| Fallback solo per guasti di servizio | Un errore di validazione non significa che il provider sia down. | Gemini rimane responsabile degli errori logici; Groq subentra su connessione, timeout, 5xx, 429 ed errori interni del provider. | Passare a Groq su qualsiasi errore. |
| URL di base del primario non collegato | L'endpoint configurato è OpenAI-compatible, il client usato è nativo. | Mantenere la configurazione originale e usare il client nativo. | Collegare l'URL, che produce un errore di route non trovata. |
| Catalogo LLM minificato | Il catalogo completo occupava troppi token e il piano di riserva ha un limite basso. | Rimuovere le etichette e mantenere regole, tipi e descrizioni. | Inviare il catalogo completo a ogni richiesta. |
| Regole sulle date nel prompt | Il modello produceva intervalli non sempre corretti. | Anno completo dal primo gennaio al 31 dicembre, anno e mese dal primo all'ultimo giorno, altrimenti richiesta di chiarimenti. | Inventare gli estremi mancanti. |
| Retry limitato a due tentativi | La validazione può respingere una richiesta costruita male. | Rimandare l'errore al modello una volta, poi chiedere chiarimenti. | Accettare la prima richiesta anche se non valida. |
| Endpoint di test rimossi | Due rotte servivano solo a ispezionare la traduzione. | Mantenere solo le rotte effettivamente usate. | Lasciare endpoint duplicati o fuorvianti. |
| Namespace allineati alle cartelle | La cartella di mapping usava un namespace diverso dal percorso. | Rinominare il namespace in quello coerente e aggiornare i riferimenti. | Lasciare l'incongruenza. |
| Tipo di esito costruzione rimosso | Il tipo non veniva usato. | Costruire la risposta direttamente nel servizio. | Mantenere un modello morto. |
| Test nella repository ma non nel deploy | I test devono essere eseguiti e restare allineati al codice. | Stesso repository, progetto separato, publish puntata sul progetto web. | Branch parallelo definitivo o repository di deploy separata. |
| Descrizioni in un file separato | I testi per l'utente non devono stare nel catalogo del modello. | `descriptions.json` con nomi logici, caricato all'avvio. | Mettere le descrizioni nel catalogo LLM. |

## Limiti noti

| Limite | Impatto | Mitigazione |
|---|---|---|
| Il primo tentativo del modello può produrre un valore scalare per l'intervallo. | Log di retry e una chiamata extra al provider. | Prompt rafforzato e correzione automatica al secondo tentativo. |
| Lo schema del valore dei filtri non impone un array. | Non è possibile obbligare il modello in modo deterministico senza uno schema personalizzato. | Regole in prosa; normalizzazione non applicata. |
| `clarification` non è un tool. | Una data insufficiente, un report fallito, l'assenza di un report da spiegare o nessuna descrizione trovata producono il tipo chiarimenti. | Da valutare solo se serve un canale dedicato. |
| Credenziali e stringa di connessione. | Nel repository i valori sono vuoti; vanno forniti dall'ambiente. | Usare user-secrets o variabili d'ambiente e ruotare periodicamente le chiavi. |
| Piano Groq con circa 8.000 token al minuto. | Chiamate ravvicinate in fallback possono ricevere un errore di limite. | Mantenere Groq come riserva. |
| Cache dei lookup in memoria. | La cache si ricostruisce dopo un riavvio. | Riscaldamento all'avvio e caricamento lazy. |
| Dipendenza da PostgreSQL. | Nessun report senza database raggiungibile. | Verificare la connessione in fase di deploy. |
| Commento e messaggio di errore del controller lookup con percorso plurale. | Possono ingannare chi legge il codice o riceve il 404. | La rotta effettiva resta singolare (`/api/lookup`). |
| `descriptions.json` deve restare allineato a mappa e catalogo. | Un nome logico assente o rinominato produce descrizioni non trovate. | Verificare i tre file quando si aggiungono o rinominano tabelle e campi. |
| File di richieste HTTP di esempio con endpoint di prova. | Può suggerire chiamate non più esistenti. | Fare riferimento agli endpoint documentati. |
| Ramo errori operazione non valida troppo ampio. | Alcuni errori interni potrebbero essere mappati come 400. | Restringere la condizione a errori di argomento più specifici. |

## Verifica delle decisioni

Le scelte sul fallback, sul catalogo, sulle descrizioni e sugli endpoint sono state verificate con prove manuali sull'endpoint di chat: panoramica 200, report 200 con filtri su anno e mese e 408 ordini nel 1997. Il retry resta osservabile nei log e non viene presentato come completamente eliminato.
