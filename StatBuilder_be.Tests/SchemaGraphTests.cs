using StatBuilder_be.Report.Models;

namespace StatBuilder_be.Tests;

public class SchemaGraphTests
{
    /// <summary>Crea un arco (chiave esterna) tra due tabelle.</summary>
    private static GraphEdge Edge(string from, string to) =>
        new()
        {
            From = new GraphEndpoint { Table = from, Column = "id" },
            To = new GraphEndpoint { Table = to, Column = "id" },
        };

    [Fact]
    public void ShortestPath_DirectEdge_ReturnsOneEdge()
    {
        // Arrange
        var graph = new SchemaGraph();
        graph.Edges.Add(Edge("orders", "customers"));

        // Act
        var path = graph.ShortestPath("orders", "customers");

        // Assert
        var edge = Assert.Single(path);
        Assert.Equal("orders", edge.From.Table);
        Assert.Equal("customers", edge.To.Table);
    }

    [Fact]
    public void ShortestPath_TwoHops_ReturnsEdgesInOrder()
    {
        // Arrange
        var graph = new SchemaGraph();
        graph.Edges.Add(Edge("orders", "customers"));
        graph.Edges.Add(Edge("customers", "countries"));

        // Act
        var path = graph.ShortestPath("orders", "countries");

        // Assert
        Assert.Equal(2, path.Count);
        Assert.Equal("orders", path[0].From.Table);
        Assert.Equal("customers", path[0].To.Table);
        Assert.Equal("customers", path[1].From.Table);
        Assert.Equal("countries", path[1].To.Table);
    }

    [Fact]
    public void ShortestPath_ReverseDirection_StillFindsEdge()
    {
        // Arrange: l'arco va da customers a orders, ma io cerco orders -> customers
        var graph = new SchemaGraph();
        graph.Edges.Add(Edge("customers", "orders"));

        // Act
        var path = graph.ShortestPath("orders", "customers");

        // Assert
        Assert.Single(path);
    }

    [Fact]
    public void ShortestPath_IgnoresSelfReference()
    {
        // Arrange: employees -> employees è una self-reference e va ignorata
        var graph = new SchemaGraph();
        graph.Edges.Add(Edge("employees", "employees"));
        graph.Edges.Add(Edge("employees", "orders"));

        // Act
        var path = graph.ShortestPath("employees", "orders");

        // Assert
        var edge = Assert.Single(path);
        Assert.Equal("orders", edge.To.Table);
    }

    [Fact]
    public void ShortestPath_NoPath_ThrowsArgumentException()
    {
        // Arrange
        var graph = new SchemaGraph();
        graph.Edges.Add(Edge("orders", "customers"));

        // Act
        var ex = Assert.Throws<ArgumentException>(() =>
            graph.ShortestPath("orders", "products")
        );

        // Assert
        Assert.Contains("Nessun percorso", ex.Message);
    }

    [Fact]
    public void ShortestPath_SameTable_ReturnsEmptyList()
    {
        // Arrange
        var graph = new SchemaGraph();

        // Act
        var path = graph.ShortestPath("orders", "orders");

        // Assert
        Assert.Empty(path);
    }

    [Fact]
    public void HasTable_ReturnsTrueOnlyWhenTableExists()
    {
        // Arrange
        var graph = new SchemaGraph();
        graph.Nodes.Add(new GraphNode { Table = "orders" });

        // Act + Assert
        Assert.True(graph.HasTable("orders"));
        Assert.False(graph.HasTable("products"));
    }
}
