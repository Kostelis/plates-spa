using System.Net;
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
}
