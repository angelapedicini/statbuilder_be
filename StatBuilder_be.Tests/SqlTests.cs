using System.Text.Json;
using NpgsqlTypes;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Tests;

public class SqlTests
{
    /// <summary>Crea un JsonElement da una stringa JSON (senza lasciare aperto il documento).</summary>
    private static JsonElement Json(string text)
    {
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    /// <summary>Crea un contesto vuoto, sufficiente per testare i parametri.</summary>
    private static QueryContext NewContext()
    {
        return new QueryContext(new SchemaGraph(), new());
    }

    [Fact]
    public void Q_EscapesDoubleQuotes()
    {
        Assert.Equal("\"a\"\"b\"", Sql.Q("a\"b"));
    }

    [Fact]
    public void Normalize_ReplacesDotAndTrims()
    {
        Assert.Equal("orders__order_date", Sql.Normalize("orders.order_date"));
        Assert.Equal("orders__id", Sql.Normalize("  orders.id  "));
    }

    [Fact]
    public void ValidAlias_AcceptsSafeName()
    {
        Assert.Equal("totale_1", Sql.ValidAlias("totale_1"));
    }

    [Theory]
    [InlineData("Totale")]
    [InlineData("totale-1")]
    [InlineData("1totale")]
    [InlineData("totale uno")]
    public void ValidAlias_RejectsUnsafeName(string alias)
    {
        Assert.Throws<ArgumentException>(() => Sql.ValidAlias(alias));
    }

    [Fact]
    public void RequireColumn_ReturnsNormalizedName()
    {
        // Arrange
        var ctx = NewContext();
        ctx.SetColumns(new[] { ("orders__id", "number") });

        // Act
        var name = Sql.RequireColumn(ctx, "orders.id");

        // Assert
        Assert.Equal("orders__id", name);
    }

    [Fact]
    public void RequireColumn_ThrowsWhenColumnMissing()
    {
        // Arrange
        var ctx = NewContext();
        ctx.SetColumns(new[] { ("orders__id", "number") });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => Sql.RequireColumn(ctx, "orders.total"));
    }

    [Theory]
    [InlineData("smallint", "number")]
    [InlineData("integer", "number")]
    [InlineData("numeric", "number")]
    [InlineData("double precision", "number")]
    [InlineData("date", "date")]
    [InlineData("timestamp without time zone", "date")]
    [InlineData("boolean", "bool")]
    [InlineData("character varying", "text")]
    [InlineData("uuid", "text")]
    public void Categorize_ReturnsExpectedCategory(string dataType, string expected)
    {
        Assert.Equal(expected, Sql.Categorize(dataType));
    }

    [Fact]
    public void ToParam_Number_AddsNumericParameter()
    {
        // Arrange
        var ctx = NewContext();

        // Act
        var placeholder = Sql.ToParam(Json("123.45"), "number", ctx, "orders.total");

        // Assert
        Assert.Equal("@p0", placeholder);
        var param = Assert.Single(ctx.Parameters);
        Assert.Equal(NpgsqlDbType.Numeric, param.NpgsqlDbType);
        Assert.Equal(123.45m, Assert.IsType<decimal>(param.Value));
    }

    [Fact]
    public void ToParam_NumberFromString_AddsNumericParameter()
    {
        // Arrange
        var ctx = NewContext();

        // Act
        Sql.ToParam(Json("\"10\""), "number", ctx, "orders.total");

        // Assert
        var param = Assert.Single(ctx.Parameters);
        Assert.Equal(10m, Assert.IsType<decimal>(param.Value));
    }

    [Fact]
    public void ToParam_Date_AddsDateParameter()
    {
        // Arrange
        var ctx = NewContext();

        // Act
        Sql.ToParam(Json("\"2024-01-15\""), "date", ctx, "orders.order_date");

        // Assert
        var param = Assert.Single(ctx.Parameters);
        Assert.Equal(NpgsqlDbType.Date, param.NpgsqlDbType);
        Assert.Equal(new DateTime(2024, 1, 15), Assert.IsType<DateTime>(param.Value));
    }

    [Fact]
    public void ToParam_Bool_AddsBooleanParameter()
    {
        // Arrange
        var ctx = NewContext();

        // Act
        Sql.ToParam(Json("true"), "bool", ctx, "orders.shipped");

        // Assert
        var param = Assert.Single(ctx.Parameters);
        Assert.Equal(NpgsqlDbType.Boolean, param.NpgsqlDbType);
        Assert.True(Assert.IsType<bool>(param.Value));
    }

    [Fact]
    public void ToParam_Text_AddsTextParameter()
    {
        // Arrange
        var ctx = NewContext();

        // Act
        Sql.ToParam(Json("\"Italy\""), "text", ctx, "customers.country");

        // Assert
        var param = Assert.Single(ctx.Parameters);
        Assert.Equal(NpgsqlDbType.Text, param.NpgsqlDbType);
        Assert.Equal("Italy", Assert.IsType<string>(param.Value));
    }

    [Fact]
    public void ToParam_NumberWithText_ThrowsArgumentException()
    {
        // Arrange
        var ctx = NewContext();

        // Act + Assert
        Assert.Throws<ArgumentException>(() =>
            Sql.ToParam(Json("\"abc\""), "number", ctx, "orders.total")
        );
    }

    [Fact]
    public void ToParam_TextWithNumber_ThrowsArgumentException()
    {
        // Arrange
        var ctx = NewContext();

        // Act + Assert
        Assert.Throws<ArgumentException>(() =>
            Sql.ToParam(Json("5"), "text", ctx, "customers.country")
        );
    }
}
