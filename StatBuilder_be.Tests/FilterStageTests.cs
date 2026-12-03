using System.Text.Json;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Tests;

public class FilterStageTests
{
    private const string Previous = "prev";

    /// <summary>Crea un JsonElement da una stringa JSON.</summary>
    private static JsonElement Json(string text)
    {
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    /// <summary>Crea un contesto con le colonne indicate (nome normalizzato e tipo).</summary>
    private static QueryContext Context(params (string Name, string Type)[] columns)
    {
        var ctx = new QueryContext(new SchemaGraph(), new());
        ctx.SetColumns(columns);
        return ctx;
    }

    [Fact]
    public void Build_Comparison_UsesParameter()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "gt", Json("100")) });

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("\"orders__freight_amount\" > @p0", sql);
        var param = Assert.Single(ctx.Parameters);
        Assert.Equal(100m, Assert.IsType<decimal>(param.Value));
    }

    [Fact]
    public void Build_LikeOnText_UsesIlike()
    {
        // Arrange
        var ctx = Context(("customers__country_name", "text"));
        var stage = new FilterStage(
            new() { new FilterSpec("customers.country_name", "like", Json("\"ita\"")) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("\"customers__country_name\" ILIKE @p0", sql);
        Assert.Equal("ita", Assert.IsType<string>(ctx.Parameters[0].Value));
    }

    [Fact]
    public void Build_LikeOnNumber_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "like", Json("\"1\"")) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_In_AddsOneParameterPerValue()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(
            new() { new FilterSpec("orders.freight_amount", "in", Json("[10, 20]")) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("\"orders__freight_amount\" IN (@p0, @p1)", sql);
        Assert.Equal(2, ctx.Parameters.Count);
    }

    [Fact]
    public void Build_InWithEmptyArray_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "in", Json("[]")) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_InWithMoreThan200Values_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var values = string.Join(",", Enumerable.Range(1, 201));
        var stage = new FilterStage(
            new() { new FilterSpec("orders.freight_amount", "in", Json($"[{values}]")) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_Between_UsesTwoParameters()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(
            new() { new FilterSpec("orders.freight_amount", "between", Json("[10, 20]")) }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("\"orders__freight_amount\" BETWEEN @p0 AND @p1", sql);
    }

    [Fact]
    public void Build_BetweenWithThreeValues_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(
            new() { new FilterSpec("orders.freight_amount", "between", Json("[10, 20, 30]")) }
        );

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_IsNull_AddsNoParameter()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "is_null") });

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("\"orders__freight_amount\" IS NULL", sql);
        Assert.Empty(ctx.Parameters);
    }

    [Fact]
    public void Build_IsNotNull_AddsNoParameter()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "is_not_null") });

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains("\"orders__freight_amount\" IS NOT NULL", sql);
        Assert.Empty(ctx.Parameters);
    }

    [Fact]
    public void Build_UnknownOperator_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "boh", Json("1")) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_ComparisonWithoutValue_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.freight_amount", "eq") });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_UnknownColumn_ThrowsArgumentException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new() { new FilterSpec("orders.total", "eq", Json("1")) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(Previous, ctx));
    }

    [Fact]
    public void Build_MultipleFilters_JoinsWithAnd()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(
            new()
            {
                new FilterSpec("orders.freight_amount", "gt", Json("10")),
                new FilterSpec("orders.freight_amount", "lt", Json("100")),
            }
        );

        // Act
        var sql = stage.Build(Previous, ctx);

        // Assert
        Assert.Contains(" AND ", sql);
        Assert.Equal(2, ctx.Parameters.Count);
    }

    [Fact]
    public void Build_WithoutPreviousCte_ThrowsInvalidOperationException()
    {
        // Arrange
        var ctx = Context(("orders__freight_amount", "number"));
        var stage = new FilterStage(new());

        // Act + Assert
        Assert.Throws<InvalidOperationException>(() => stage.Build(null, ctx));
    }
}
