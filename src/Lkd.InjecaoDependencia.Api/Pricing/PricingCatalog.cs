namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>
/// As chaves de <see cref="IPricingPolicy"/> efetivamente registradas, em ordem alfabética (ordinal).
/// Montado pelo próprio <c>AddPricingPolicies</c> — nada de constante fixa, porque a lista muda com a
/// configuração (peça 6). No Spring, a mesma lista sai de graça: são as chaves do
/// <c>Map&lt;String, PricingPolicy&gt;</c> injetado.
/// </summary>
public sealed class PricingCatalog(IEnumerable<string> keys)
{
    public IReadOnlyList<string> Keys { get; } = keys.Order(StringComparer.Ordinal).ToList();
}
