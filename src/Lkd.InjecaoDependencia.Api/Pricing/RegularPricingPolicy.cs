namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>Política <c>regular</c>: 0% de desconto; sempre registrada.</summary>
public sealed class RegularPricingPolicy : IPricingPolicy
{
    public int DiscountPercent => 0;
}
