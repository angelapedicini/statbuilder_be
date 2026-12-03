namespace StatBuilder_be.Report.Mapping
{
    /// <summary>Il contrario di RequestTranslator: traduce i nomi delle colonne delle righe risultato
    /// dal nome tecnico della pipeline ("customers__company_name") all'etichetta italiana
    /// ("Ragione sociale"). Si applica subito dopo la query, così né l'LLM né la UI
    /// vedono mai i nomi del database.</summary>
    public class ResultTranslator
    {
        private readonly SchemaMap _map;

        /// <summary>Crea il traduttore con la mappa che contiene le etichette delle colonne.</summary>
        public ResultTranslator(SchemaMap map)
        {
            _map = map;
        }

        /// <summary>Sostituisce i nomi tecnici delle colonne con le etichette italiane.
        /// I valori delle righe non cambiano.</summary>
        /// <param name="rows">Righe appena lette dal database (nome tecnico -> valore).</param>
        /// <returns>Le stesse righe con le colonne rinominate.</returns>
        public List<Dictionary<string, object?>> Translate(List<Dictionary<string, object?>> rows)
        {
            if (rows.Count == 0)
                return rows;

            // Le colonne sono le stesse in tutte le righe: i nomi si calcolano una volta sola
            var names = BuildNames(rows[0].Keys);

            return rows.Select(row => row.ToDictionary(pair => names[pair.Key], pair => pair.Value))
                .ToList();
        }

        /// <summary>Costruisce la tabella nome tecnico -> nome da mostrare,
        /// garantendo che due colonne non finiscano mai con lo stesso nome.</summary>
        private Dictionary<string, string> BuildNames(IEnumerable<string> keys)
        {
            var keyList = keys.ToList();

            // 1) Etichetta dallo schema; se non esiste (alias di calcoli e aggregazioni
            //    scelti dall'LLM, es. "fatturato_totale") il nome resta quello che è.
            var labels = keyList.ToDictionary(
                key => key,
                key => _map.ColumnLabels.TryGetValue(key, out var label) ? label : key
            );

            // 2) Stessa etichetta su colonne diverse (es. "ID cliente" in orders e in customers):
            //    si aggiunge la tabella tra parentesi, così non si perdono dati.
            var duplicated = labels
                .Values.GroupBy(label => label, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<string, string>();

            foreach (var key in keyList)
            {
                var label = labels[key];

                if (duplicated.Contains(label) && TryGetTableLabel(key, out var tableLabel))
                    label = $"{label} ({tableLabel})";

                // 3) Ultima rete di sicurezza: un nome non può comparire due volte
                var unique = label;
                var n = 2;
                while (!used.Add(unique))
                    unique = $"{label} ({n++})";

                result[key] = unique;
            }

            return result;
        }

        /// <summary>Ricava l'etichetta della tabella dal nome tecnico di una colonna
        /// ("orders__ship_country" -> "Ordini"). False se non è una colonna di tabella (es. un alias).</summary>
        private bool TryGetTableLabel(string key, out string tableLabel)
        {
            var index = key.IndexOf("__", StringComparison.Ordinal);

            if (index > 0)
            {
                var dbTable = key[..index];
                var table = _map.Tables.Values.FirstOrDefault(t =>
                    t.DbName.Equals(dbTable, StringComparison.OrdinalIgnoreCase)
                );

                if (table is not null)
                {
                    tableLabel = table.Label;
                    return true;
                }
            }

            tableLabel = "";
            return false;
        }
    }
}
