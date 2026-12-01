namespace StatBuilder_be.Report.Models
{
    /// <summary>Una tabella e i campi che si vogliono leggere.
    /// Esempio JSON: { "table": "orders", "fields": ["order_id", "order_date"] }</summary>
    public record TableSelection(string Table, List<string> Fields);
}