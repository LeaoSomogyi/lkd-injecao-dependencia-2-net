using Lkd.InjecaoDependencia.Api.Configuration;
using Lkd.InjecaoDependencia.Api.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Driver;

namespace Lkd.InjecaoDependencia.Tests.Infrastructure;

/// <summary>
/// Sobe a API inteira em memória (TestServer) a partir do <c>Program</c> real — com
/// <c>ValidateScopes</c>/<c>ValidateOnBuild</c> ligados — trocando só o que encosta no Mongo.
/// </summary>
/// <remarks>
/// O fake entra POR BAIXO do decorator: registramos o <see cref="InMemoryProductRepository"/> com a mesma
/// chave do repository Mongo (<c>"mongoProductRepository"</c>). O decorator continua na cadeia:
/// <c>CountingProductRepository → InMemoryProductRepository</c>.
/// </remarks>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key";

    /// <summary>Hora fixa dos testes (já truncada em milissegundos).</summary>
    public static readonly DateTimeOffset FixedNow = new(2026, 12, 8, 1, 0, 0, 123, TimeSpan.Zero);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        ConfigureSettings(builder);

        builder.ConfigureTestServices(services =>
        {
            // 1) Sem Mongo: nem o client, nem o database, nem o repository Mongo ficam no container.
            //    Se sobrasse alguém dependendo deles, o ValidateOnBuild derrubaria a factory.
            services.RemoveAll<IMongoClient>();
            services.RemoveAll<IMongoDatabase>();
            RemoveKeyed(services, typeof(IProductRepository), RepositoryServiceCollectionExtensions.InnerKey);

            // 2) O fake, com a MESMA chave: é ele que o decorator vai receber.
            services.AddKeyedSingleton<IProductRepository, InMemoryProductRepository>(
                RepositoryServiceCollectionExtensions.InnerKey);

            // 3) Relógio fixo. Aqui ganha por ser o ÚLTIMO registro (a regra padrão do container);
            //    o ClockTests mostra o TryAdd* recuando quando o registro vem ANTES.
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedNow));

            // 4) Chave conhecida pelos testes (PostConfigure roda depois de toda a configuração).
            services.PostConfigure<AppOptions>(options => options.ApiKey = ApiKey);
        });
    }

    /// <summary>
    /// Gancho para configurações que precisam existir ANTES do <c>Program.cs</c> registrar os serviços
    /// (o <c>if</c> do <c>AddPricingPolicies</c>). Use <c>builder.UseSetting(...)</c> aqui.
    /// </summary>
    protected virtual void ConfigureSettings(IWebHostBuilder builder)
    {
    }

    private static void RemoveKeyed(IServiceCollection services, Type serviceType, object key)
    {
        var descriptors = services
            .Where(d => d.IsKeyedService && d.ServiceType == serviceType && Equals(d.ServiceKey, key))
            .ToList();

        foreach (var descriptor in descriptors)
        {
            services.Remove(descriptor);
        }
    }
}

/// <summary>
/// A mesma API com a campanha Black Friday DESLIGADA (peça 6).
/// </summary>
/// <remarks>
/// PEGADINHA: o <c>if</c> que registra a política roda no <c>Program.cs</c>, durante o registro dos
/// serviços. <c>UseSetting</c> chega a tempo (o <c>WebApplicationFactory</c> repassa as configurações do
/// host como argumentos de linha de comando para o <c>WebApplication.CreateBuilder(args)</c>);
/// <c>ConfigureAppConfiguration</c> é aplicado no <c>Build()</c>, tarde demais para esse <c>if</c>.
/// </remarks>
public sealed class BlackFridayOffFactory : ApiFactory
{
    protected override void ConfigureSettings(IWebHostBuilder builder) =>
        builder.UseSetting("App:Pricing:BlackFriday:Enabled", "false");
}
