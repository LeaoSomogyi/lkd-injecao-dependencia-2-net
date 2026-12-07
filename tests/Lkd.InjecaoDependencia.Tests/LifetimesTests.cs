using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.InjecaoDependencia.Tests.Infrastructure;
using static Lkd.InjecaoDependencia.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>Peças 1 (lifetimes) e 2 (RequestContext por requisição).</summary>
public sealed class LifetimesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Lifetimes_has_the_same_shape_as_the_java_repo()
    {
        var root = await GetLifetimes(factory.CreateClient());

        Assert.Equal("aspnetcore-10", root.GetProperty("stack").GetString());
        Assert.Equal(
            new[] { "stack", "requestId", "singleton", "scoped", "transient", "transientFromProvider", "created" },
            root.EnumerateObject().Select(p => p.Name).ToArray());

        foreach (var name in new[] { "singleton", "scoped", "transient" })
        {
            var comparison = root.GetProperty(name);
            Assert.Matches("^[0-9a-f]{8}$", comparison.GetProperty("controller").GetString());
            Assert.Matches("^[0-9a-f]{8}$", comparison.GetProperty("service").GetString());
        }

        Assert.Equal(
            new[] { "singleton", "scoped", "transient" },
            root.GetProperty("created").EnumerateObject().Select(p => p.Name).ToArray());
    }

    [Fact]
    public async Task Singleton_is_stable_scoped_is_per_request_and_transient_is_always_new()
    {
        var client = factory.CreateClient();

        var first = await GetLifetimes(client);
        var second = await GetLifetimes(client);

        // Dentro de UMA requisição: singleton e scoped são a mesma instância no controller e no service.
        Assert.True(first.GetProperty("singleton").GetProperty("same").GetBoolean());
        Assert.True(first.GetProperty("scoped").GetProperty("same").GetBoolean());
        Assert.False(first.GetProperty("transient").GetProperty("same").GetBoolean());
        Assert.False(first.GetProperty("transientFromProvider").GetProperty("same").GetBoolean());

        // Entre requisições: singleton igual, scoped diferente.
        Assert.Equal(Id(first, "singleton"), Id(second, "singleton"));
        Assert.NotEqual(Id(first, "scoped"), Id(second, "scoped"));
    }

    [Fact]
    public async Task Transient_in_the_controller_changes_between_requests()
    {
        // O contraponto do repo Java: lá o controller é singleton e o prototype injetado nele
        // é criado UMA vez (dependência cativa) — o transient.controller NÃO muda.
        // Aqui o controller nasce a cada requisição, então o transient também.
        var client = factory.CreateClient();

        var first = await GetLifetimes(client);
        var second = await GetLifetimes(client);

        Assert.NotEqual(Id(first, "transient"), Id(second, "transient"));
    }

    [Fact]
    public async Task Each_request_creates_four_transients_and_one_scoped()
    {
        // controller (1) + LifetimeService (1) + provider (2) = 4. No Java: só os 2 do provider.
        var client = factory.CreateClient();

        var first = await GetLifetimes(client);
        var second = await GetLifetimes(client);

        Assert.Equal(4, Created(second, "transient") - Created(first, "transient"));
        Assert.Equal(1, Created(second, "scoped") - Created(first, "scoped"));
        Assert.Equal(Created(first, "singleton"), Created(second, "singleton"));
    }

    [Fact]
    public async Task RequestContext_receives_the_correlation_id_header()
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/di/lifetimes");
        request.Headers.Add("X-Correlation-Id", "smoke-123");

        var response = await client.SendAsync(request);
        var root = await ReadJson(response);

        Assert.Equal("smoke-123", root.GetProperty("requestId").GetString());
        Assert.Equal("smoke-123", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("tem espaco")]
    [InlineData("<script>")]
    public async Task Missing_or_unsafe_correlation_id_is_replaced_by_a_new_guid(string? incoming)
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/di/lifetimes");
        if (incoming is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", incoming);
        }

        var response = await client.SendAsync(request);
        var root = await ReadJson(response);

        var requestId = root.GetProperty("requestId").GetString();
        Assert.True(Guid.TryParse(requestId, out _), requestId);
        Assert.Equal(requestId, Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
    }

    [Fact]
    public async Task Correlation_id_header_is_present_on_4xx()
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/products")
        {
            Content = JsonContent.Create(new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 }),
        };
        request.Headers.Add("X-Correlation-Id", "erro-401");

        var response = await client.SendAsync(request);

        var root = await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal("erro-401", root.GetProperty("correlationId").GetString());
    }

    private static async Task<JsonElement> GetLifetimes(HttpClient client) =>
        await ReadJson(await client.GetAsync("/api/di/lifetimes"));

    private static string? Id(JsonElement root, string lifetime) =>
        root.GetProperty(lifetime).GetProperty("controller").GetString();

    private static long Created(JsonElement root, string lifetime) =>
        root.GetProperty("created").GetProperty(lifetime).GetInt64();
}
