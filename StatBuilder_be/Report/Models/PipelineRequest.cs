using System.Text.Json;

namespace StatBuilder_be.Report.Models
{
    /// <summary>Calcolo riga per riga.
    /// Op binari/n-ari: add | sub | multiply | divide
    /// Op su date (1 arg, colonna data): year | month | quarter | day | year_month
    /// Op round: [colonna] oppure [colonna, cifre]  (default 2 cifre)
    /// Args: nomi di colonna ("order_details.quantity"), alias di calcoli precedenti, oppure costanti numeriche.</summary>
    public record CalcSpec(string Alias, string Op, List<string> Args);

    /// <summary>Filtro (le condizioni sono sempre in AND).
    /// Op: eq | ne | gt | gte | lt | lte | like | in | between | is_null | is_not_null
    /// Value: numero, stringa, "yyyy-MM-dd" per le date, array per in/between.</summary>
    public record FilterSpec(string Column, string Op, JsonElement? Value = null);

    /// <summary>Func: count | count_distinct | sum | avg | min | max. Column può essere "*" solo per count.</summary>
    public record AggSpec(string Func, string Column, string? Alias = null);

    /// <summary>'By' e 'Aggregations' sono facoltativi: un group può avere solo aggregazioni
    /// (statistica complessiva, es. "quanti ordini in totale") oppure solo colonne 'By'.
    /// Devono essere nullable, altrimenti ASP.NET li considera obbligatori e rifiuta
    /// (400) il contesto che il frontend rimanda indietro.</summary>
    public record GroupSpec(List<string>? By = null, List<AggSpec>? Aggregations = null);

    /// <summary>Dir: asc | desc</summary>
    public record OrderSpec(string Column, string Dir = "asc");

    /// <summary>Ordine degli stadi: join -> calcs -> filters -> group -> postCalcs -> postFilters -> orderBy -> limit</summary>
    public record PipelineRequest(
        List<TableSelection> Tables,
        List<CalcSpec>? Calcs = null,
        List<FilterSpec>? Filters = null,
        GroupSpec? Group = null,
        List<CalcSpec>? PostCalcs = null,
        List<FilterSpec>? PostFilters = null,
        List<OrderSpec>? OrderBy = null,
        int Limit = 100);
}