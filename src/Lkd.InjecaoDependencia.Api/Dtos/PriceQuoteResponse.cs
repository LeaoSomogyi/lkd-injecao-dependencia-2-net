namespace Lkd.InjecaoDependencia.Api.Dtos;

/// <summary>
/// Resposta de <c>GET /api/products/{id}/price?policy=...</c>:
/// <c>{ "productId", "policy", "basePrice", "discountPercent", "finalPrice" }</c>.
/// </summary>
public sealed record PriceQuoteResponse(
    string ProductId,
    string Policy,
    decimal BasePrice,
    int DiscountPercent,
    decimal FinalPrice);
