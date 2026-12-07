using Lkd.InjecaoDependencia.Api.Repositories;

namespace Lkd.InjecaoDependencia.Api.Configuration;

/// <summary>
/// Peça 4 — <b>decorator à mão</b>. O container padrão do .NET não tem decorator nativo
/// (a biblioteca <c>Scrutor</c> tem um <c>services.Decorate&lt;,&gt;()</c>; aqui, de propósito, sem ela).
/// </summary>
/// <remarks>
/// <para>
/// O repository "de verdade" é registrado como <b>keyed service</b> com a chave
/// <see cref="InnerKey"/> (<c>"mongoProductRepository"</c>) — o paralelo exato do
/// <c>@Repository("mongoProductRepository")</c> + <c>@Qualifier("mongoProductRepository")</c> do Spring.
/// Quem pede <see cref="IProductRepository"/> SEM chave recebe o decorator (o paralelo do <c>@Primary</c>).
/// </para>
/// <para>
/// Por que keyed e não <c>AddScoped&lt;MongoProductRepository&gt;()</c>? Porque assim o "miolo" do decorator
/// é um <see cref="IProductRepository"/> qualquer: nos testes basta registrar o fake em memória com a mesma
/// chave e o decorator continua na cadeia (<c>CountingProductRepository → InMemoryProductRepository</c>).
/// </para>
/// </remarks>
public static class RepositoryServiceCollectionExtensions
{
    /// <summary>Chave do repository "de verdade" (o mesmo nome do bean no repo Java).</summary>
    public const string InnerKey = "mongoProductRepository";

    public static IServiceCollection AddProductRepository(this IServiceCollection services)
    {
        // Contadores por operação: singleton (sobrevivem entre requisições).
        services.AddSingleton<RepositoryMetrics>();

        // O "miolo": o repository Mongo, identificado por chave.
        services.AddKeyedScoped<IProductRepository, MongoProductRepository>(InnerKey);

        // O decorator: registro por FACTORY. Usamos um método (e não uma lambda) de propósito:
        // o tipo de retorno dele (CountingProductRepository) fica visível por reflexão em
        // ServiceDescriptor.ImplementationFactory.Method.ReturnType — é assim que o
        // /api/di/registrations consegue dizer qual é a implementação (ver RegistrationCatalog).
        // PEGADINHA: com factory, ServiceDescriptor.ImplementationType é null.
        services.AddScoped<IProductRepository>(CreateCountingRepository);

        return services;
    }

    private static CountingProductRepository CreateCountingRepository(IServiceProvider serviceProvider) =>
        new(
            serviceProvider.GetRequiredKeyedService<IProductRepository>(InnerKey),
            serviceProvider.GetRequiredService<RepositoryMetrics>());
}
