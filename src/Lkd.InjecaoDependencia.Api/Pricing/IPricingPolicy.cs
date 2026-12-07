namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>
/// Peça 3 — VÁRIAS implementações da mesma interface, cada uma registrada com uma <b>chave</b>
/// (keyed services, .NET 8+). No Spring: o nome do bean é a chave, e quem quer todas recebe
/// <c>Map&lt;String, PricingPolicy&gt;</c>.
/// </summary>
public interface IPricingPolicy
{
    /// <summary>Desconto em pontos percentuais (0 a 100).</summary>
    int DiscountPercent { get; }
}
