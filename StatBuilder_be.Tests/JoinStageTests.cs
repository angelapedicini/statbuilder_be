using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Services.Stages;

namespace StatBuilder_be.Tests;

public class JoinStageTests
{
    /// <summary>Crea un grafo con le tabelle indicate (nodi).</summary>
    private static SchemaGraph Graph(params string[] tables)
    {
        var graph = new SchemaGraph();
        foreach (var table in tables)
            graph.Nodes.Add(new GraphNode { Table = table });
        return graph;
    }

    /// <summary>Crea un arco (chiave esterna) tra due tabelle e colonne.</summary>
    private static GraphEdge Edge(string fromTable, string fromColumn, string toTable, string toColumn) =>
        new()
        {
            From = new GraphEndpoint { Table = fromTable, Column = fromColumn },
            To = new GraphEndpoint { Table = toTable, Column = toColumn },
        };

    [Fact]
    public void Build_DirectJoin_AddsLeftJoin()
    {
        // Arrange
        var graph = Graph("orders", "customers");
        graph.Edges.Add(Edge("orders", "customer_id", "customers", "id"));
        var ctx = new QueryContext(
            graph,
            new()
            {
                [("orders", "order_id")] = "number",
                [("customers", "company_name")] = "text",
            }
        );
        var stage = new JoinStage(
            new()
            {
                new TableSelection("orders", new() { "order_id" }),
                new TableSelection("customers", new() { "company_name" }),
            }
        );

        // Act
        var sql = stage.Build(null, ctx);

        // Assert
        Assert.Contains("FROM \"orders\" t0", sql);
        Assert.Contains("LEFT JOIN \"customers\" t1 ON t1.\"id\" = t0.\"customer_id\"", sql);
        Assert.Equal(new[] { "orders__order_id", "customers__company_name" }, ctx.Columns);
        Assert.Equal("text", ctx.Types["customers__company_name"]);
    }

    [Fact]
    public void Build_MultiHop_AddsAllJoins()
    {
        // Arrange
        var graph = Graph("orders", "customers", "countries");
        graph.Edges.Add(Edge("orders", "customer_id", "customers", "id"));
        graph.Edges.Add(Edge("customers", "country_id", "countries", "id"));
        var ctx = new QueryContext(
            graph,
            new()
            {
                [("orders", "order_id")] = "number",
                [("customers", "company_name")] = "text",
                [("countries", "country_name")] = "text",
            }
        );
        var stage = new JoinStage(
            new()
            {
                new TableSelection("orders", new() { "order_id" }),
                new TableSelection("customers", new() { "company_name" }),
                new TableSelection("countries", new() { "country_name" }),
            }
        );

        // Act
        var sql = stage.Build(null, ctx);

        // Assert
        Assert.Contains("LEFT JOIN \"customers\" t1", sql);
        Assert.Contains("LEFT JOIN \"countries\" t2 ON t2.\"id\" = t1.\"country_id\"", sql);
    }

    [Fact]
    public void Build_UnknownTable_ThrowsArgumentException()
    {
        // Arrange
        var graph = Graph("orders");
        var ctx = new QueryContext(graph, new() { [("orders", "order_id")] = "number" });
        var stage = new JoinStage(new() { new TableSelection("products", new() { "id" }) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(null, ctx));
    }

    [Fact]
    public void Build_TableWithoutFields_ThrowsArgumentException()
    {
        // Arrange
        var graph = Graph("orders");
        var ctx = new QueryContext(graph, new());
        var stage = new JoinStage(new() { new TableSelection("orders", new()) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(null, ctx));
    }

    [Fact]
    public void Build_UnknownColumn_ThrowsArgumentException()
    {
        // Arrange
        var graph = Graph("orders");
        var ctx = new QueryContext(graph, new());
        var stage = new JoinStage(new() { new TableSelection("orders", new() { "mistero" }) });

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(null, ctx));
    }

    [Fact]
    public void Build_NoTables_ThrowsArgumentException()
    {
        // Arrange
        var graph = Graph("orders");
        var ctx = new QueryContext(graph, new());
        var stage = new JoinStage(new());

        // Act + Assert
        Assert.Throws<ArgumentException>(() => stage.Build(null, ctx));
    }

    [Fact]
    public void Build_FieldRequestedTwice_AddsColumnOnce()
    {
        // Arrange
        var graph = Graph("orders");
        var ctx = new QueryContext(graph, new() { [("orders", "order_id")] = "number" });
        var stage = new JoinStage(
            new()
            {
                new TableSelection("orders", new() { "order_id" }),
                new TableSelection("orders", new() { "order_id" }),
            }
        );

        // Act
        stage.Build(null, ctx);

        // Assert
        Assert.Single(ctx.Columns);
    }
}
