namespace Lkd.InjecaoDependencia.Api.Lifetimes;

public static class LifetimeServiceCollectionExtensions
{
    /// <summary>
    /// Peça 1: no .NET o lifetime é escolhido EM CADA REGISTRO (não há padrão implícito).
    /// No Spring, o padrão é singleton e os outros escopos vêm por anotação na classe.
    /// </summary>
    public static IServiceCollection AddLifetimeProbes(this IServiceCollection services)
    {
        services.AddSingleton<SingletonProbe>();   // uma instância para a aplicação inteira
        services.AddScoped<ScopedProbe>();         // uma por requisição (escopo do HttpContext)
        services.AddTransient<TransientProbe>();   // uma NOVA a cada resolução
        services.AddScoped<LifetimeService>();
        return services;
    }
}
