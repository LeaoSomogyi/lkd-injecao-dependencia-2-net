using Lkd.InjecaoDependencia.Api.Domain;
using Lkd.InjecaoDependencia.Api.Dtos;
using Lkd.InjecaoDependencia.Api.Repositories;

namespace Lkd.InjecaoDependencia.Api.Pricing;

/// <summary>
/// Peça 3 — escolhe a política de preço pela CHAVE recebida na query string.
/// <b>Scoped</b> aqui; <b>singleton</b> no Spring (o padrão de lá).
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item><c>[FromKeyedServices("regular")]</c> no construtor = o <c>@Qualifier("regular")</c> do Spring.</item>
///   <item>Para escolher em RUNTIME, pela chave, usamos o <see cref="IServiceProvider"/> do escopo:
///   <c>GetKeyedService&lt;IPricingPolicy&gt;(key)</c> devolve <c>null</c> para chave inexistente.
///   No Spring, o mesmo papel é do <c>Map&lt;String, PricingPolicy&gt;</c> injetado.</item>
///   <item>NÃO usamos <c>KeyedService.AnyKey</c>: o comportamento dele mudou no .NET 10 (ver README).</item>
/// </list>
/// </remarks>
public sealed class PricingService(
    [FromKeyedServices(PricingKeys.Regular)] IPricingPolicy defaultPolicy,
    IServiceProvider serviceProvider,
    PricingCatalog catalog,
    IProductRepository repository)
{
    public async Task<PriceQuoteResponse> QuoteAsync(string productId, string? policy, CancellationToken cancellationToken = default)
    {
        // Ordem combinada com o repo Java: valida a política ANTES de buscar o produto.
        var (key, pricingPolicy) = ResolvePolicy(policy);

        var product = await repository.GetByIdAsync(productId, cancellationToken)
            ?? throw new ProductNotFoundException(productId);

        // HALF_UP do Java = MidpointRounding.AwayFromZero. decimal: sem erro de ponto flutuante.
        var finalPrice = Math.Round(
            product.Price * (100 - pricingPolicy.DiscountPercent) / 100m,
            2,
            MidpointRounding.AwayFromZero);

        return new PriceQuoteResponse(
            product.Id ?? productId,
            key,
            product.Price,
            pricingPolicy.DiscountPercent,
            finalPrice);
    }

    private (string Key, IPricingPolicy Policy) ResolvePolicy(string? policy)
    {
        if (string.IsNullOrWhiteSpace(policy))
        {
            return (PricingKeys.Regular, defaultPolicy);
        }

        var resolved = serviceProvider.GetKeyedService<IPricingPolicy>(policy)
            ?? throw new UnknownPricingPolicyException(policy, catalog.Keys);

        return (policy, resolved);
    }
}
