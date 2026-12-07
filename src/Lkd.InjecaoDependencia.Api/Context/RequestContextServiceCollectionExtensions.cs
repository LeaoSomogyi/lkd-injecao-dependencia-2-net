namespace Lkd.InjecaoDependencia.Api.Context;

public static class RequestContextServiceCollectionExtensions
{
    /// <summary>Peça 2: um <see cref="RequestContext"/> por requisição (scoped).</summary>
    public static IServiceCollection AddRequestContext(this IServiceCollection services)
    {
        services.AddScoped<RequestContext>();
        return services;
    }
}
