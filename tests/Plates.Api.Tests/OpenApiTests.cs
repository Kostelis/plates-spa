using System.Net;
using System.Text.Json;
using Plates.Api.Tests.Infrastructure;

namespace Plates.Api.Tests;

[Collection(ApiCollection.Name)]
public class OpenApiTests(PlatesApiFactory factory)
{
    [Fact]
    public async Task PublishesOpenApiDocumentInDevelopment()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"openapi\"", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OpenApiDocument_IncludesAccountEndpointsAndBearerScheme()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Contains("\"/auth/login\"", document);
        Assert.Contains("\"/me\"", document);
        Assert.Contains("\"bearer\"", document);
    }

    [Fact]
    public async Task OpenApiDocument_IncludesCatalogueAndProgramEndpoints()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Contains("\"/exercises\"", document);
        Assert.Contains("\"/programs\"", document);
    }

    [Fact]
    public async Task OpenApiDocument_IncludesAssignmentAndTargetsEndpoints()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Contains("\"/clients/{clientId}/program\"", document);
        Assert.Contains("\"/me/targets\"", document);
    }

    [Fact]
    public async Task OpenApiDocument_IncludesTheWorkoutEndpoint()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Contains("\"/workouts\"", document);
    }

    [Fact]
    public async Task OpenApiDocument_ListsTheWorkoutSubmitResponses_200_201_400_409()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var responses = json.RootElement.GetProperty("paths").GetProperty("/workouts").GetProperty("post").GetProperty("responses");
        Assert.Equal(["200", "201", "400", "409"], responses.EnumerateObject().Select(r => r.Name).Order());
    }

    [Fact]
    public async Task OpenApiDocument_ListsTheClientListResponses_200()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var responses = json.RootElement.GetProperty("paths").GetProperty("/clients").GetProperty("get").GetProperty("responses");
        Assert.Equal(["200"], responses.EnumerateObject().Select(r => r.Name).Order());
    }

    [Fact]
    public async Task OpenApiDocument_ListsTheClientDecisionsResponses_200_404()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var responses = json.RootElement.GetProperty("paths").GetProperty("/clients/{clientId}/decisions").GetProperty("get").GetProperty("responses");
        Assert.Equal(["200", "404"], responses.EnumerateObject().Select(r => r.Name).Order());
    }

    [Theory]
    [InlineData("/workouts")]
    [InlineData("/programs")]
    public async Task OpenApiDocument_Documents400ErrorsList(string path)
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var root = json.RootElement;
        var problem = ProblemSchema(root, path, "400");
        var errors = Resolve(root, problem.GetProperty("properties").GetProperty("errors"));
        Assert.Contains("array", TypeNames(errors));

        var item = Resolve(root, errors.GetProperty("items"));
        var properties = item.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order();
        Assert.Equal(["exerciseId", "exerciseIndex", "message", "setNumber"], properties);
        Assert.Equal(["message"], item.GetProperty("required").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task OpenApiDocument_ListsTheProgramEditResponses_200_400_404_409()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var responses = json.RootElement.GetProperty("paths").GetProperty("/programs/{programId}").GetProperty("put").GetProperty("responses");
        Assert.Equal(["200", "400", "404", "409"], responses.EnumerateObject().Select(r => r.Name).Order());
    }

    [Fact]
    public async Task OpenApiDocument_DocumentsTheProgramEdit400ErrorsList()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var root = json.RootElement;
        var problem = ProblemSchema(root, "/programs/{programId}", "400", "put");
        var errors = Resolve(root, problem.GetProperty("properties").GetProperty("errors"));
        Assert.Contains("array", TypeNames(errors));
        var item = Resolve(root, errors.GetProperty("items"));
        Assert.Contains("exerciseIndex", item.GetProperty("properties").EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task OpenApiDocument_DocumentsLogin401AsProblemDetails()
    {
        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(document);
        var root = json.RootElement;
        var problem = ProblemSchema(root, "/auth/login", "401");
        var properties = problem.GetProperty("properties");
        Assert.True(properties.TryGetProperty("status", out _));
        Assert.True(properties.TryGetProperty("detail", out _));
    }

    /// <summary>The resolved <c>application/problem+json</c> schema of a response (a POST's by default).</summary>
    private static JsonElement ProblemSchema(JsonElement root, string path, string status, string method = "post")
    {
        var response = root.GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses").GetProperty(status);
        return Resolve(root, response.GetProperty("content").GetProperty("application/problem+json").GetProperty("schema"));
    }

    /// <summary>Follows a local <c>$ref</c> (<c>#/components/schemas/...</c>) to its schema.</summary>
    private static JsonElement Resolve(JsonElement root, JsonElement schema)
    {
        if (!schema.TryGetProperty("$ref", out var reference))
        {
            return schema;
        }

        var name = reference.GetString()!.Split('/')[^1];
        return root.GetProperty("components").GetProperty("schemas").GetProperty(name);
    }

    /// <summary>A schema's <c>type</c>, a string or (with null) an array in OpenAPI 3.1.</summary>
    private static string[] TypeNames(JsonElement schema)
    {
        var type = schema.GetProperty("type");
        return type.ValueKind == JsonValueKind.Array ? [.. type.EnumerateArray().Select(t => t.GetString()!)] : [type.GetString()!];
    }
}
