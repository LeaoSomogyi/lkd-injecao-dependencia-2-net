using Lkd.InjecaoDependencia.Api.Configuration;
using Lkd.InjecaoDependencia.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>
/// Bônus da peça 6 — <c>TryAddSingleton</c>, o <c>@ConditionalOnMissingBean</c> do .NET.
/// </summary>
public sealed class ClockTests
{
    private static readonly FixedTimeProvider FixedClock = new(ApiFactory.FixedNow);

    [Fact]
    public void Default_clock_is_TimeProvider_System()
    {
        var services = new ServiceCollection();

        services.AddApplicationClock();

        using var provider = services.BuildServiceProvider();
        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void A_clock_registered_before_wins_over_the_default()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(FixedClock);   // a aplicação (ou o teste) registra primeiro...

        services.AddApplicationClock();                     // ...e o TryAdd* recua

        using var provider = services.BuildServiceProvider();
        Assert.Same(FixedClock, provider.GetRequiredService<TimeProvider>());
        Assert.Single(services, d => d.ServiceType == typeof(TimeProvider));
    }

    [Fact]
    public void Without_TryAdd_the_last_registration_wins()
    {
        // Para comparar: se a "biblioteca" usasse AddSingleton, ela atropelaria o relógio da aplicação.
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(FixedClock);
        services.AddSingleton(TimeProvider.System);

        using var provider = services.BuildServiceProvider();
        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());

        // E os dois continuam lá: IEnumerable<T> devolve TODOS os registros.
        Assert.Equal(2, provider.GetServices<TimeProvider>().Count());
    }
}
