namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>Política <c>black-friday</c>: 30% de desconto; registrada SÓ se <c>App:Pricing:BlackFriday:Enabled</c> for <c>true</c> (peça 6).</summary>
public sealed class BlackFridayPricingPolicy : IPricingPolicy
{
    public int DiscountPercent => 30;
}
