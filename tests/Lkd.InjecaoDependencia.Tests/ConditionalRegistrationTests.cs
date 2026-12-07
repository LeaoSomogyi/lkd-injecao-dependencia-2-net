using System.Net;
using System.Net.Http.Json;
using Lkd.InjecaoDependencia.Api.Pricing;
using Lkd.InjecaoDependencia.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Lkd.InjecaoDependencia.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>
/// Peça 6 — registro condicional por configuração (o <c>if</c> do <c>AddPricingPolicies</c>).
/// Primeiro direto no <see cref="IServiceCollection"/> (o paralelo do <c>ApplicationContextRunner</c>
/// do Spring); depois a API inteira com a campanha desligada.
/// </summary>
public sealed class ConditionalRegistrationTests
{
    [Theory]
    [InlineData(null, false)]     // chave ausente => desligada (como o @ConditionalOnProperty sem matchIfMissing)
    [InlineData("false", false)]
    [InlineData("true", true)]
    public void Black_friday_exists_only_when_the_configuration_enables_it(string? enabled, bool expected)
    {
        var settings = new Dictionary<string, string?>();
        if (enabled is not null)
        {
            settings[PricingServiceCollectionExtensions.BlackFridayEnabledKey] = enabled;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();

        services.AddPricingPolicies(configuration);

        var registered = services.Any(d => d.IsKeyedService && Equals(d.ServiceKey, PricingKeys.BlackFriday));
        Assert.Equal(expected, registered);

        // O PricingService (scoped) só depende das políticas e do catálogo; os demais não importam aqui.
        using var provider = services.BuildServiceProvider();
        Assert.Equal(expected, provider.GetKeyedService<IPricingPolicy>(PricingKeys.BlackFriday) is not null);
        Assert.NotNull(provider.GetKeyedService<IPricingPolicy>(PricingKeys.Regular));

        var catalog = provider.GetRequiredService<PricingCatalog>();
        Assert.Equal(
            expected ? new[] { "black-friday", "clearance", "regular" } : new[] { "clearance", "regular" },
            catalog.Keys);
    }
}

/// <summary>A API inteira com <c>App:Pricing:BlackFriday:Enabled=false</c> (via <c>UseSetting</c>).</summary>
public sealed class BlackFridayDisabledTests(BlackFridayOffFactory factory) : IClassFixture<BlackFridayOffFactory>
{
    [Fact]
    public async Task Black_friday_policy_returns_400_and_lists_only_the_registered_keys()
    {
        var client = factory.CreateClient();
        var id = await CreateProductAsync(client);

        var response = await client.GetAsync($"/api/products/{id}/price?policy=black-friday");

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("Unknown pricing policy", root.GetProperty("title").GetString());
        Assert.Equal(
            "Pricing policy 'black-friday' does not exist. Available: clearance, regular.",
            root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Other_policies_keep_working()
    {
        var client = factory.CreateClient();
        var id = await CreateProductAsync(client);

        var clearance = await ReadJson(await client.GetAsync($"/api/products/{id}/price?policy=clearance"));
        Assert.Equal(99.95m, clearance.GetProperty("finalPrice").GetDecimal());

        var regular = await ReadJson(await client.GetAsync($"/api/products/{id}/price"));
        Assert.Equal("regular", regular.GetProperty("policy").GetString());
    }

    [Fact]
    public async Task Black_friday_disappears_from_registrations()
    {
        var root = await ReadJson(await factory.CreateClient().GetAsync("/api/di/registrations"));

        var names = root.GetProperty("services").EnumerateArray()
            .Select(s => s.GetProperty("name").GetString())
            .ToList();

        Assert.DoesNotContain("black-friday", names);
        Assert.Contains("clearance", names);
        Assert.Contains("regular", names);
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
