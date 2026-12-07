using System.Net;
using System.Net.Http.Json;
using Lkd.InjecaoDependencia.Tests.Infrastructure;
using static Lkd.InjecaoDependencia.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>Peça 3 — várias implementações (keyed services) escolhidas pela chave.</summary>
public sealed class PricingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("black-friday", 30, "139.93")]
    [InlineData("clearance", 50, "99.95")]
    [InlineData("regular", 0, "199.90")]
    public async Task Price_applies_the_policy_chosen_by_key(string policy, int discount, string finalPrice)
    {
        var client = factory.CreateClient();
        var id = await CreateProductAsync(client);

        var root = await ReadJson(await client.GetAsync($"/api/products/{id}/price?policy={policy}"));

        Assert.Equal(
            new[] { "productId", "policy", "basePrice", "discountPercent", "finalPrice" },
            root.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(id, root.GetProperty("productId").GetString());
        Assert.Equal(policy, root.GetProperty("policy").GetString());
        Assert.Equal(199.90m, root.GetProperty("basePrice").GetDecimal());
        Assert.Equal(discount, root.GetProperty("discountPercent").GetInt32());
        Assert.Equal(decimal.Parse(finalPrice, System.Globalization.CultureInfo.InvariantCulture), root.GetProperty("finalPrice").GetDecimal());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?policy=")]
    public async Task Missing_or_empty_policy_falls_back_to_regular(string query)
    {
        var client = factory.CreateClient();
        var id = await CreateProductAsync(client);

        var root = await ReadJson(await client.GetAsync($"/api/products/{id}/price{query}"));

        Assert.Equal("regular", root.GetProperty("policy").GetString());
        Assert.Equal(0, root.GetProperty("discountPercent").GetInt32());
        Assert.Equal(199.90m, root.GetProperty("finalPrice").GetDecimal());
    }

    [Fact]
    public async Task Unknown_policy_returns_400_with_the_registered_keys()
    {
        var client = factory.CreateClient();
        var id = await CreateProductAsync(client);

        var response = await client.GetAsync($"/api/products/{id}/price?policy=natal");

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("Unknown pricing policy", root.GetProperty("title").GetString());
        Assert.Equal(
            "Pricing policy 'natal' does not exist. Available: black-friday, clearance, regular.",
            root.GetProperty("detail").GetString());
        Assert.False(root.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task Policy_is_validated_before_the_product_lookup()
    {
        var client = factory.CreateClient();

        var unknownBoth = await client.GetAsync("/api/products/665f1f77bcf86cd799439011/price?policy=natal");
        await AssertProblem(unknownBoth, HttpStatusCode.BadRequest);

        var unknownProduct = await client.GetAsync("/api/products/665f1f77bcf86cd799439011/price?policy=clearance");
        var root = await AssertProblem(unknownProduct, HttpStatusCode.NotFound);
        Assert.Equal("Product not found", root.GetProperty("title").GetString());
    }

    private static async Task<string> CreateProductAsync(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/products")
        {
            Content = JsonContent.Create(new { name = "Teclado", sku = "KB-001", price = 199.90m, stock = 10 }),
        };
        request.Headers.Add("X-Api-Key", ApiFactory.ApiKey);

        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ProductDto>();
        return created!.Id;
    }
}
