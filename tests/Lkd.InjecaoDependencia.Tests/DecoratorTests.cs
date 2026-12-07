using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.InjecaoDependencia.Api.Repositories;
using Lkd.InjecaoDependencia.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Lkd.InjecaoDependencia.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>Peça 4 — decorator montado por factory, sem Scrutor.</summary>
public sealed class DecoratorTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Chain_has_the_decorator_on_top_of_the_fake()
    {
        var root = await ReadJson(await factory.CreateClient().GetAsync("/api/di/decorator"));

        // Com Mongo real (smoke test) o segundo elo é "MongoProductRepository".
        Assert.Equal(
            new[] { "CountingProductRepository", "InMemoryProductRepository" },
            root.GetProperty("chain").EnumerateArray().Select(e => e.GetString()).ToArray());

        Assert.Equal(
            new[] { "findAll", "findById", "insert", "update", "deleteById" },
            root.GetProperty("calls").EnumerateObject().Select(p => p.Name).ToArray());
    }

    [Fact]
    public async Task Every_repository_operation_is_counted()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);

        var before = await GetCalls(client);

        var created = await (await client.PostAsJsonAsync(
                "/api/products",
                new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 }))
            .Content.ReadFromJsonAsync<ProductDto>();
        await client.GetAsync("/api/products");
        await client.GetAsync($"/api/products/{created!.Id}");
        await client.GetAsync($"/api/products/{created.Id}/price?policy=clearance");
        await client.PutAsJsonAsync($"/api/products/{created.Id}", new { name = "Teclado", sku = "KB-001", price = 10m, stock = 1 });
        await client.DeleteAsync($"/api/products/{created.Id}");

        var after = await GetCalls(client);

        Assert.Equal(1, Delta("insert"));
        Assert.Equal(1, Delta("findAll"));
        Assert.Equal(3, Delta("findById")); // GET por id + /price + o GET que o PUT faz antes de atualizar
        Assert.Equal(1, Delta("update"));
        Assert.Equal(1, Delta("deleteById"));

        long Delta(string operation) =>
            after.GetProperty(operation).GetInt64() - before.GetProperty(operation).GetInt64();
    }

    [Fact]
    public void Unkeyed_IProductRepository_is_the_decorator_and_the_inner_is_resolved_by_key()
    {
        using var scope = factory.Services.CreateScope();

        // "Último registro vence" / sem chave = o decorator (o paralelo do @Primary).
        var repository = scope.ServiceProvider.GetRequiredService<IProductRepository>();
        var counting = Assert.IsType<CountingProductRepository>(repository);

        // Com a chave = o "miolo" (o paralelo do @Qualifier("mongoProductRepository")).
        var inner = scope.ServiceProvider.GetRequiredKeyedService<IProductRepository>("mongoProductRepository");
        Assert.Same(inner, counting.Inner);
        Assert.IsType<InMemoryProductRepository>(inner);
    }

    private static async Task<JsonElement> GetCalls(HttpClient client) =>
        (await ReadJson(await client.GetAsync("/api/di/decorator"))).GetProperty("calls");
}
