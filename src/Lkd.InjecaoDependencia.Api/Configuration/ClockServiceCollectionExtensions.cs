using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Lkd.InjecaoDependencia.Api.Configuration;

/// <summary>
/// Bônus da peça 6 — <c>TryAdd*</c>, o equivalente do <c>@ConditionalOnMissingBean</c> do Spring.
/// </summary>
public static class ClockServiceCollectionExtensions
{
    /// <summary>
    /// Registra o relógio padrão (<see cref="TimeProvider.System"/>) <b>só se ninguém registrou um antes</b>.
    /// </summary>
    /// <remarks>
    /// É o padrão que as bibliotecas .NET usam em todo lugar: o <c>AddXxx()</c> da biblioteca usa
    /// <c>TryAdd*</c> para que um registro feito ANTES pela aplicação "ganhe". (Um registro feito DEPOIS
    /// ganha de qualquer jeito, pela regra do "último registro vence".) No Spring:
    /// <c>@Bean @ConditionalOnMissingBean Clock clock()</c>, que recua se já houver um <c>Clock</c>.
    /// </remarks>
    public static IServiceCollection AddApplicationClock(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
