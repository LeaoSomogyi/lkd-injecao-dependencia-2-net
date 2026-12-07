using Lkd.InjecaoDependencia.Api.Dtos;

namespace Lkd.InjecaoDependencia.Api.Configuration;

/// <summary>
/// Peça 5 — introspecção do container. Recebe uma "foto" do <see cref="IServiceCollection"/>
/// (tirada no <c>Program.cs</c>, depois de todos os registros) e guarda só os registros
/// <b>da aplicação</b>, já normalizados para o <c>/api/di/registrations</c>.
/// </summary>
/// <remarks>
/// <para>
/// No .NET, o <see cref="IServiceCollection"/> é literalmente uma <c>List&lt;ServiceDescriptor&gt;</c>:
/// cada item diz o contrato (<see cref="ServiceDescriptor.ServiceType"/>), o lifetime e COMO criar
/// (tipo, instância ou factory). Não há nome: só os keyed services têm uma chave. No Spring, todo bean
/// tem nome e quem responde a mesma pergunta é o <c>ConfigurableListableBeanFactory</c>.
/// </para>
/// <para>
/// PEGADINHA: em registros <b>keyed</b>, ler <see cref="ServiceDescriptor.ImplementationType"/>,
/// <see cref="ServiceDescriptor.ImplementationInstance"/> ou <see cref="ServiceDescriptor.ImplementationFactory"/>
/// LANÇA <see cref="InvalidOperationException"/>. É preciso usar as versões <c>Keyed*</c>.
/// </para>
/// </remarks>
public sealed class RegistrationCatalog
{
    private const string RootNamespace = "Lkd.InjecaoDependencia.Api";

    // Fora da lista, como no repo Java (pacotes controller e config).
    private static readonly string[] ExcludedNamespaces =
    [
        RootNamespace + ".Controllers",
        RootNamespace + ".Configuration",
    ];

    public RegistrationCatalog(IEnumerable<ServiceDescriptor> descriptors)
    {
        Services = descriptors
            .Select(ToRegistration)
            .OfType<ServiceRegistration>()
            .OrderBy(r => r.Contract, StringComparer.Ordinal)
            .ThenBy(r => r.Implementation, StringComparer.Ordinal)
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();
    }

    public IReadOnlyList<ServiceRegistration> Services { get; }

    private static ServiceRegistration? ToRegistration(ServiceDescriptor descriptor)
    {
        var implementationType = ImplementationTypeOf(descriptor);

        // Filtro: o tipo "que importa" (a implementação, se conhecida; senão o contrato) precisa ser da
        // aplicação. Isso tira a infraestrutura do framework (MVC, Options, Logging, OpenAPI...), o
        // IMongoClient/IMongoDatabase (factory que devolve tipo do driver) e o TimeProvider.System.
        var typeOfInterest = implementationType ?? descriptor.ServiceType;
        if (!IsApplicationType(typeOfInterest))
        {
            return null;
        }

        return new ServiceRegistration(
            Contract: descriptor.ServiceType.Name,
            Implementation: implementationType?.Name ?? "factory",
            Lifetime: descriptor.Lifetime switch
            {
                ServiceLifetime.Singleton => "singleton",
                ServiceLifetime.Scoped => "scoped",
                _ => "transient",
            },
            // No .NET só o keyed service tem "nome". No Spring, TODO bean tem.
            Name: descriptor.IsKeyedService ? descriptor.ServiceKey?.ToString() : null);
    }

    /// <summary>
    /// A implementação de um registro: o tipo (<c>AddScoped&lt;I, T&gt;</c>), o tipo da instância
    /// (<c>AddSingleton(obj)</c>) ou, para factory, o tipo de RETORNO do método da factory — que só é
    /// útil quando a factory é um método com retorno concreto (ver <c>AddProductRepository</c>).
    /// Uma lambda <c>sp =&gt; new X()</c> registrada como <c>AddScoped&lt;IX&gt;</c> devolve <c>IX</c>.
    /// </summary>
    private static Type? ImplementationTypeOf(ServiceDescriptor descriptor)
    {
        if (descriptor.IsKeyedService)
        {
            return descriptor.KeyedImplementationType
                ?? descriptor.KeyedImplementationInstance?.GetType()
                ?? ConcreteReturnType(descriptor.KeyedImplementationFactory?.Method.ReturnType, descriptor.ServiceType);
        }

        return descriptor.ImplementationType
            ?? descriptor.ImplementationInstance?.GetType()
            ?? ConcreteReturnType(descriptor.ImplementationFactory?.Method.ReturnType, descriptor.ServiceType);
    }

    private static Type? ConcreteReturnType(Type? returnType, Type serviceType) =>
        returnType is not null && returnType != serviceType && returnType != typeof(object) && !returnType.IsInterface
            ? returnType
            : null;

    private static bool IsApplicationType(Type type)
    {
        var ns = type.Namespace ?? string.Empty;
        var inApplication = ns == RootNamespace || ns.StartsWith(RootNamespace + ".", StringComparison.Ordinal);
        return inApplication
            && !ExcludedNamespaces.Any(excluded =>
                ns == excluded || ns.StartsWith(excluded + ".", StringComparison.Ordinal));
    }
}
