namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>
/// Peças 3 e 6 — registro PROGRAMÁTICO das políticas de preço (o "BeanRegistrar" do .NET é só um
/// extension method sobre <see cref="IServiceCollection"/>).
/// </summary>
public static class PricingServiceCollectionExtensions
{
    /// <summary>Chave de configuração da campanha (env: <c>App__Pricing__BlackFriday__Enabled</c>).</summary>
    public const string BlackFridayEnabledKey = "App:Pricing:BlackFriday:Enabled";

    public static IServiceCollection AddPricingPolicies(this IServiceCollection services, IConfiguration configuration)
    {
        var keys = new List<string>();

        services.AddKeyedSingleton<IPricingPolicy, RegularPricingPolicy>(PricingKeys.Regular);
        keys.Add(PricingKeys.Regular);

        services.AddKeyedSingleton<IPricingPolicy, ClearancePricingPolicy>(PricingKeys.Clearance);
        keys.Add(PricingKeys.Clearance);

        // Peça 6 — REGISTRO CONDICIONAL. O container padrão do .NET não tem nada parecido com o
        // @ConditionalOnProperty do Spring: o "condicional" é C# comum, avaliado UMA vez, enquanto o
        // IServiceCollection é montado. Sem a chave (ou com "false"), a política simplesmente não existe
        // no container. Consequências:
        //   - a configuração precisa existir ANTES deste ponto (nos testes: UseSetting, não
        //     ConfigureAppConfiguration — ver README);
        //   - não dá para usar IOptions<T> aqui: o provider ainda nem existe.
        // (Microsoft.FeatureManagement resolve OUTRO problema: feature flag em runtime, com o serviço
        // sempre registrado.)
        if (configuration.GetValue(BlackFridayEnabledKey, false))
        {
            services.AddKeyedSingleton<IPricingPolicy, BlackFridayPricingPolicy>(PricingKeys.BlackFriday);
            keys.Add(PricingKeys.BlackFriday);
        }

        // As chaves EFETIVAMENTE registradas (mudam com a configuração), em ordem alfabética, para a
        // mensagem do 400. Keyed services não são "listáveis" pelo container: guardamos à parte.
        services.AddSingleton(new PricingCatalog(keys));

        services.AddScoped<PricingService>();

        return services;
    }
}
