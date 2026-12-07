namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>
/// Política de preço inexistente no container. O <c>GlobalExceptionHandler</c> traduz para 400
/// (title <c>"Unknown pricing policy"</c>); a mensagem vira o <c>detail</c> (mesmo texto do repo Java).
/// </summary>
public sealed class UnknownPricingPolicyException(string policy, IReadOnlyList<string> available)
    : Exception($"Pricing policy '{policy}' does not exist. Available: {string.Join(", ", available)}.")
{
    public string Policy { get; } = policy;
}
