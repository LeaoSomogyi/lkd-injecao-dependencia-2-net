namespace Lkd.InjecaoDependencia.Api.Dtos;

/// <summary>
/// Resposta de <c>GET /api/di/lifetimes</c> (mesmas chaves JSON do repo Java).
/// </summary>
public sealed record LifetimesResponse(
    string Stack,
    string RequestId,
    ProbeComparison Singleton,
    ProbeComparison Scoped,
    ProbeComparison Transient,
    ProviderComparison TransientFromProvider,
    CreatedCounters Created);

/// <summary>Id da sonda injetada no controller x no <c>LifetimeService</c>.</summary>
public sealed record ProbeComparison(string Controller, string Service, bool Same);

/// <summary>Dois pedidos seguidos ao <c>IServiceProvider</c> (no Java, ao <c>ObjectProvider</c>).</summary>
public sealed record ProviderComparison(string First, string Second, bool Same);

/// <summary>Instâncias criadas desde que o processo subiu (contadores estáticos das sondas).</summary>
public sealed record CreatedCounters(long Singleton, long Scoped, long Transient);
