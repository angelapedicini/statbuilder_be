using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Tests;

public class CalcStageTests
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
    public void Build_AddColumnAndConstant_AddsColumn()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("totale", "add", new() { "orders.freight_amount", "10" }) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("AS \"totale\"", sql);
        Assert.Contains("+ @p0", sql);
        Assert.Contains("orders__freight_amount", ctx.Columns);
        Assert.Equal("number", ctx.Types["totale"]);
    }

    [Fact]
    public void Build_Divide_WrapsDivisorInNullIf()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("medio", "divide", new() { "orders.freight_amount", "2" }) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("NULLIF(@p0, 0)", sql);
    }

    [Fact]
    public void Build_SubWithThreeArguments_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new()
            {
                new CalcSpec("differenza", "sub", new() { "orders.freight_amount", "1", "2" }),
            }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_AddWithOneArgument_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(new() { new CalcSpec("totale", "add", new() { "1" }) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_RoundWithoutDigits_UsesDefaultTwo()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("arrotondato", "round", new() { "orders.freight_amount" }) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("ROUND((", sql);
        Assert.Contains(", 2)", sql);
    }

    [Fact]
    public void Build_RoundWithInvalidDigits_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("arrotondato", "round", new() { "orders.freight_amount", "7" }) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_Year_ExtractsYearAsNumber()
    {
        // Arrange
        var ctx = Context(("orders__order_date", "date"));
        var stage = new CalcStage(new() { new CalcSpec("anno", "year", new() { "orders.order_date" }) });

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("EXTRACT(YEAR FROM \"orders__order_date\")::int", sql);
        Assert.Equal("number", ctx.Types["anno"]);
    }

    [Fact]
    public void Build_YearMonth_ReturnsText()
    {
        // Arrange
        var ctx = Context(("orders__order_date", "date"));
        var stage = new CalcStage(
            new() { new CalcSpec("anno_mese", "year_month", new() { "orders.order_date" }) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("to_char(\"orders__order_date\", 'YYYY-MM')", sql);
        Assert.Equal("text", ctx.Types["anno_mese"]);
    }

    [Fact]
    public void Build_DateOperationOnNumber_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(new() { new CalcSpec("anno", "year", new() { "orders.freight_amount" }) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_UnknownOperator_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("boh", "sconosciuto", new() { "orders.freight_amount" }) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_NonNumericColumnInArithmetic_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("customers__country_name", "text"));
        var stage = new CalcStage(
            new() { new CalcSpec("totale", "add", new() { "customers.country_name", "1" }) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_UnsafeAlias_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("Totale", "add", new() { "orders.freight_amount", "1" }) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_DuplicateAlias_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"), ("totale", "number"));
        var stage = new CalcStage(
            new() { new CalcSpec("totale", "add", new() { "orders.freight_amount", "1" }) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_WithoutPreviousCte_ThrowsInvalidOperationException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new CalcStage(new());

        // Act + Assert
        Assert.Throws<InvalidOperationException>(() => stage.Build(null, ctx));
    }
}
