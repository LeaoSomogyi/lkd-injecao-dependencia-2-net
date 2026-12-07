using System.Text.Json;
using Lkd.InjecaoDependencia.Tests.Infrastructure;
using static Lkd.InjecaoDependencia.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>Peça 5 — introspecção do container (<c>/api/di/registrations</c>).</summary>
public sealed class RegistrationsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed record Entry(string? Contract, string? Implementation, string? Lifetime, string? Name);

    private async Task<(string? Stack, List<Entry> Services)> GetRegistrations()
    {
        var root = await ReadJson(await factory.CreateClient().GetAsync("/api/di/registrations"));
        var services = root.GetProperty("services").EnumerateArray()
            .Select(s =>
            {
                Assert.Equal(
                    new[] { "contract", "implementation", "lifetime", "name" },
                    s.EnumerateObject().Select(p => p.Name).ToArray());
                var name = s.GetProperty("name");
                return new Entry(
                    s.GetProperty("contract").GetString(),
                    s.GetProperty("implementation").GetString(),
                    s.GetProperty("lifetime").GetString(),
                    name.ValueKind == JsonValueKind.Null ? null : name.GetString());
            })
            .ToList();

        return (root.GetProperty("stack").GetString(), services);
    }

    [Fact]
    public async Task Has_the_three_lifetimes()
    {
        var (stack, services) = await GetRegistrations();

        Assert.Equal("aspnetcore-10", stack);
        Assert.Contains(new Entry("SingletonProbe", "SingletonProbe", "singleton", null), services);
        Assert.Contains(new Entry("ScopedProbe", "ScopedProbe", "scoped", null), services);
        Assert.Contains(new Entry("TransientProbe", "TransientProbe", "transient", null), services);
        Assert.Contains(new Entry("RequestContext", "RequestContext", "scoped", null), services);
        Assert.Contains(new Entry("LifetimeService", "LifetimeService", "scoped", null), services);
    }

    [Fact]
    public async Task Keyed_services_have_a_name_and_the_others_do_not()
    {
        var (_, services) = await GetRegistrations();

        Assert.Contains(new Entry("IPricingPolicy", "BlackFridayPricingPolicy", "singleton", "black-friday"), services);
        Assert.Contains(new Entry("IPricingPolicy", "ClearancePricingPolicy", "singleton", "clearance"), services);
        Assert.Contains(new Entry("IPricingPolicy", "RegularPricingPolicy", "singleton", "regular"), services);
    }

    [Fact]
    public async Task Decorator_registered_by_factory_shows_its_real_implementation()
    {
        var (_, services) = await GetRegistrations();

        // Registro por factory: ImplementationType é null; o nome vem do tipo de retorno do método.
        Assert.Contains(new Entry("IProductRepository", "CountingProductRepository", "scoped", null), services);
        // O "miolo" (a foto do container é tirada no Program.cs, antes dos overrides dos testes).
        Assert.Contains(new Entry("IProductRepository", "MongoProductRepository", "scoped", "mongoProductRepository"), services);
        Assert.Contains(new Entry("RepositoryMetrics", "RepositoryMetrics", "singleton", null), services);
    }

    [Fact]
    public async Task Only_application_services_are_listed_and_sorted()
    {
        var (_, services) = await GetRegistrations();

        Assert.All(services, s => Assert.Contains(s.Lifetime, new[] { "singleton", "scoped", "transient" }));
        Assert.DoesNotContain(services, s => s.Implementation!.EndsWith("Controller", StringComparison.Ordinal));
        Assert.DoesNotContain(services, s => s.Contract == "IMongoClient" || s.Contract == "IMongoDatabase");
        Assert.DoesNotContain(services, s => s.Contract == "TimeProvider");
        Assert.DoesNotContain(services, s => s.Contract!.StartsWith("IConfigureOptions", StringComparison.Ordinal));

        var sorted = services
            .OrderBy(s => s.Contract, StringComparer.Ordinal)
            .ThenBy(s => s.Implementation, StringComparer.Ordinal)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(sorted, services);
    }
}
