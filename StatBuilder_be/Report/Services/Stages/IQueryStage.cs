using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Report.Services.Stages
{
    /// <summary>Uno stadio della pipeline (join, calcoli, filtri, group).
    /// Ogni stadio produce un SELECT che legge la CTE dello stadio precedente.</summary>
    public interface IQueryStage
    {
        /// <summary>Riceve il nome della CTE precedente (null per il primo stadio)
        /// e restituisce il proprio SELECT. Aggiorna ctx.Columns/Types con le colonne in uscita.</summary>
        string Build(string? previousCte, QueryContext ctx);
    }
}
