namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>Política <c>clearance</c>: 50% de desconto; sempre registrada.</summary>
public sealed class ClearancePricingPolicy : IPricingPolicy
{
    public int DiscountPercent => 50;
}
