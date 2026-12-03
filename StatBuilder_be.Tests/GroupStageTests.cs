using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Tests;

public class GroupStageTests
{
    private const string Previous = "prev";

    /// <summary>Crea un contesto con le colonne indicate (nome normalizzato e tipo).</summary>
    private static QueryContext Context(params (string Name, string Type)[] columns)
    {
        var ctx = new QueryContext(new SchemaGraph(), new());
        ctx.SetColumns(columns);
        return ctx;
    }

    [Fact]
    public void Build_GroupByAndSum_AddsGroupAndAggregation()
    {
        // Arrange
        var ctx = Context(("customers__country_name", "text"), ("orders__freight_amount", "number"));
        var stage = new GroupStage(
            new GroupSpec(
                new() { "customers.country_name" },
                new() { new AggSpec("sum", "orders.freight_amount", "totale") }
            )
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("GROUP BY \"customers__country_name\"", sql);
        Assert.Contains("SUM(\"orders__freight_amount\") AS \"totale\"", sql);
        Assert.Equal(new[] { "customers__country_name", "totale" }, ctx.Columns);
        Assert.Equal("number", ctx.Types["totale"]);
    }

    [Fact]
    public void Build_CountAllWithoutAlias_UsesDefaultAlias()
    {
        // Arrange
        var ctx = Context(("orders__order_id", "number"));
        var stage = new GroupStage(
            new GroupSpec(null, new() { new AggSpec("count", "*") })
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("COUNT(*) AS \"count_all\"", sql);
        Assert.Contains("count_all", ctx.Columns);
    }

    [Fact]
    public void Build_CountDistinct_UsesDistinct()
    {
        // Arrange
        var ctx = Context(("orders__customer_id", "number"));
        var stage = new GroupStage(
            new GroupSpec(null, new() { new AggSpec("count_distinct", "orders.customer_id", "clienti") })
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("COUNT(DISTINCT \"orders__customer_id\") AS \"clienti\"", sql);
    }

    [Fact]
    public void Build_MinOnText_KeepsTextType()
    {
        // Arrange
        var ctx = Context(("customers__country_name", "text"));
        var stage = new GroupStage(
            new GroupSpec(null, new() { new AggSpec("min", "customers.country_name", "primo") })
        );

        // Act
        stage.Build(Previous, ctx);

        // Assert
        Assert.Equal("text", ctx.Types["primo"]);
    }

    [Fact]
    public void Build_SumOnText_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("customers__country_name", "text"));
        var stage = new GroupStage(
            new GroupSpec(null, new() { new AggSpec("sum", "customers.country_name", "totale") })
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_StarWithSum_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__order_id", "number"));
        var stage = new GroupStage(new GroupSpec(null, new() { new AggSpec("sum", "*", "totale") }));

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_UnknownAggregation_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new GroupStage(
            new GroupSpec(null, new() { new AggSpec("mediana", "orders.freight_amount", "totale") })
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_EmptyGroup_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new GroupStage(new GroupSpec());

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_UnknownColumn_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("customers__country_name", "text"));
        var stage = new GroupStage(new GroupSpec(new() { "customers.regione" }));

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_DuplicateAlias_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new GroupStage(
            new GroupSpec(
                null,
                new()
                {
                    new AggSpec("sum", "orders.freight_amount", "totale"),
                    new AggSpec("max", "orders.freight_amount", "totale"),
                }
            )
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_WithoutPreviousCte_ThrowsInvalidOperationException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new GroupStage(new GroupSpec(null, new() { new AggSpec("count", "*") }));

        // Act + Assert
        Assert.Throws<InvalidOperationException>(() => stage.Build(null, ctx));
    }
}
