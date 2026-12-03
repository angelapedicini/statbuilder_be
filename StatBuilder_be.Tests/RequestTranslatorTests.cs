using System.Text.Json;
using Microsoft.Extensions.Configuration;
using StatBuilder_be.Report.Mapping;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;

namespace StatBuilder_be.Tests;

public class RequestTranslatorTests
{
    /// <summary>Crea un JsonElement da una stringa JSON.</summary>
    private static JsonElement Json(string text)
    {
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    /// <summary>Mappa minima con due tabelle e le operazioni usate dai test.</summary>
    private static SchemaMap Map()
    {
        var map = new SchemaMap();

        var orders = new TableMap("orders", "orders", "Ordini");
        orders.Columns["id"] = new ColumnMap("order_id", "id", "ID");
        orders.Columns["orderDate"] = new ColumnMap("order_date", "orderDate", "Data ordine");
        orders.Columns["freight"] = new ColumnMap("freight_amount", "freight", "Spedizione");
        map.Tables["orders"] = orders;

        var customers = new TableMap("customers", "customers", "Clienti");
        customers.Columns["country"] = new ColumnMap("country_name", "country", "Paese");
        map.Tables["customers"] = customers;

        map.CalcOps.Add("moltiplica", "multiply");
        map.FilterOps.Add("eq", "eq");
        map.FilterOps.Add("maggiore", "gt");
        map.AggregationOps.Add("somma", "sum");
        map.AggregationOps.Add("conta", "count");
        map.SortOps.Add("crescente", "asc");
        map.SortOps.Add("decrescente", "desc");

        return map;
    }

    /// <summary>Traduce la richiesta con una mappa senza lookup (non serve il database).</summary>
    private static async Task<PipelineRequest> Translate(PipelineRequest request)
    {
        var map = Map();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Northwind"] = "Host=localhost;Database=test",
                }
            )
            .Build();
        var translator = new RequestTranslator(map, new LookupService(configuration, map));
        return await translator.TranslateAsync(request);
    }

    private static PipelineRequest Request(params TableSelection[] tables) => new(tables.ToList());

    [Fact]
    public async Task Translate_TablesAndFields_UsesDatabaseNames()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "id", "orderDate" }));

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("orders", result.Tables[0].Table);
        Assert.Equal(new[] { "order_id", "order_date" }, result.Tables[0].Fields);
    }

    [Fact]
    public async Task Translate_UnknownTable_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("products", new() { "id" }));

        // Act
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));

        // Assert
        Assert.Contains("Tabella sconosciuta", ex.Message);
    }

    [Fact]
    public async Task Translate_UnknownField_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "mistero" }));

        // Act
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));

        // Assert
        Assert.Contains("Campo sconosciuto", ex.Message);
    }

    [Fact]
    public async Task Translate_NoTables_ThrowsArgumentException()
    {
        // Arrange
        var request = new PipelineRequest(new());

        // Act
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));

        // Assert
        Assert.Contains("almeno una tabella", ex.Message);
    }

    [Fact]
    public async Task Translate_Calc_TranslatesOperationAndArguments()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Calcs = new() { new CalcSpec("totale", "moltiplica", new() { "orders.freight", "2" }) },
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("totale", result.Calcs![0].Alias);
        Assert.Equal("multiply", result.Calcs[0].Op);
        Assert.Equal(new[] { "orders.freight_amount", "2" }, result.Calcs[0].Args);
    }

    [Fact]
    public async Task Translate_CalcWithoutAlias_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Calcs = new() { new CalcSpec("", "moltiplica", new() { "orders.freight", "2" }) },
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_CalcWithUnknownOperator_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Calcs = new() { new CalcSpec("totale", "sconosciuta", new() { "orders.freight" }) },
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_CalcUsingItself_ThrowsArgumentException()
    {
        // Arrange: l'alias non è ancora definito quando si leggono gli argomenti
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Calcs = new() { new CalcSpec("totale", "moltiplica", new() { "totale", "2" }) },
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_CalcUsingUnselectedField_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new())) with
        {
            Calcs = new() { new CalcSpec("totale", "moltiplica", new() { "orders.freight", "2" }) },
        };

        // Act
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));

        // Assert
        Assert.Contains("non è stato selezionato", ex.Message);
    }

    [Fact]
    public async Task Translate_Filter_TranslatesColumnAndOperator()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Filters = new() { new FilterSpec("orders.freight", "maggiore", Json("100")) },
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("orders.freight_amount", result.Filters![0].Column);
        Assert.Equal("gt", result.Filters[0].Op);
        Assert.Equal(100, result.Filters[0].Value!.Value.GetInt32());
    }

    [Fact]
    public async Task Translate_FilterWithUnknownOperator_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Filters = new() { new FilterSpec("orders.freight", "boh", Json("1")) },
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_FilterOnUnselectedField_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new())) with
        {
            Filters = new() { new FilterSpec("orders.freight", "eq", Json("1")) },
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_Group_TranslatesByAndAggregations()
    {
        // Arrange
        var request = Request(
            new TableSelection("orders", new() { "freight" }),
            new TableSelection("customers", new() { "country" })
        ) with
        {
            Group = new GroupSpec(
                new() { "customers.country" },
                new() { new AggSpec("somma", "orders.freight", "totale") }
            ),
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal(new[] { "customers.country_name" }, result.Group!.By);
        var agg = Assert.Single(result.Group.Aggregations!);
        Assert.Equal("sum", agg.Func);
        Assert.Equal("orders.freight_amount", agg.Column);
        Assert.Equal("totale", agg.Alias);
    }

    [Fact]
    public async Task Translate_GroupCountAll_KeepsStar()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "id" })) with
        {
            Group = new GroupSpec(null, new() { new AggSpec("conta", "*", "numero") }),
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("*", result.Group!.Aggregations![0].Column);
        Assert.Equal("count", result.Group.Aggregations[0].Func);
    }

    [Fact]
    public async Task Translate_GroupWithUnknownAggregation_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Group = new GroupSpec(null, new() { new AggSpec("mediana", "orders.freight", "tot") }),
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_GroupWithoutAlias_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Group = new GroupSpec(null, new() { new AggSpec("somma", "orders.freight") }),
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_OrderBy_TranslatesColumnAndDirection()
    {
        // Arrange
        var request = Request(new TableSelection("customers", new() { "country" })) with
        {
            OrderBy = new() { new OrderSpec("customers.country", "decrescente") },
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("customers.country_name", result.OrderBy![0].Column);
        Assert.Equal("desc", result.OrderBy[0].Dir);
    }

    [Fact]
    public async Task Translate_OrderByWithUnknownDirection_ThrowsArgumentException()
    {
        // Arrange
        var request = Request(new TableSelection("customers", new() { "country" })) with
        {
            OrderBy = new() { new OrderSpec("customers.country", "boh") },
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }

    [Fact]
    public async Task Translate_PostCalcCanUsePreviousAlias()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Calcs = new() { new CalcSpec("totale", "moltiplica", new() { "orders.freight", "2" }) },
            PostCalcs = new() { new CalcSpec("doppio", "moltiplica", new() { "totale", "2" }) },
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("totale", result.PostCalcs![0].Args[0]);
    }

    [Fact]
    public async Task Translate_PostFilterCanUseAggregationAlias()
    {
        // Arrange
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Group = new GroupSpec(
                null,
                new() { new AggSpec("somma", "orders.freight", "totale") }
            ),
            PostFilters = new() { new FilterSpec("totale", "maggiore", Json("100")) },
        };

        // Act
        var result = await Translate(request);

        // Assert
        Assert.Equal("totale", result.PostFilters![0].Column);
    }

    [Fact]
    public async Task Translate_FilterBeforeGroup_CannotUseAggregationAlias()
    {
        // Arrange: il filtro viene tradotto prima del group, l'alias non esiste ancora
        var request = Request(new TableSelection("orders", new() { "freight" })) with
        {
            Filters = new() { new FilterSpec("totale", "maggiore", Json("100")) },
            Group = new GroupSpec(
                null,
                new() { new AggSpec("somma", "orders.freight", "totale") }
            ),
        };

        // Act + Assert
        await Assert.ThrowsAsync<ArgumentException>(() => Translate(request));
    }
}
