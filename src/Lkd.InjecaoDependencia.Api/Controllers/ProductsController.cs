using System.ComponentModel;
using Lkd.InjecaoDependencia.Api.Dtos;
using Lkd.InjecaoDependencia.Api.Pricing;
using Lkd.InjecaoDependencia.Api.Services;
using Lkd.InjecaoDependencia.Api.Web;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.InjecaoDependencia.Api.Controllers;

/// <summary>
/// CRUD do catálogo + cotação por política de preço (peça 3).
/// Leitura é pública; escrita exige <c>X-Api-Key</c> (<see cref="RequireApiKeyAttribute"/>).
/// </summary>
/// <remarks>
/// Controllers NÃO são registrados no container: o MVC cria um por requisição com
/// <c>ActivatorUtilities</c>, resolvendo o construtor a partir do <c>HttpContext.RequestServices</c>.
/// Por isso um controller pode receber services scoped sem problema.
/// </remarks>
[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductService productService, PricingService pricingService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var products = await productService.GetAllAsync(cancellationToken);
        return Ok(products);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ProductResponse>> GetById(string id, CancellationToken cancellationToken)
    {
        var product = await productService.GetByIdAsync(id, cancellationToken);
        return Ok(product);
    }

    /// <summary>Peça 3: preço do produto segundo a política escolhida pela chave.</summary>
    [HttpGet("{id}/price")]
    public async Task<ActionResult<PriceQuoteResponse>> GetPrice(
        string id,
        [FromQuery, Description("Chave da política de preço: regular (padrão), black-friday (se a campanha estiver ligada) ou clearance.")]
        string? policy,
        CancellationToken cancellationToken)
    {
        var quote = await pricingService.QuoteAsync(id, policy, cancellationToken);
        return Ok(quote);
    }

    [HttpPost]
    [RequireApiKey]
    // Só documentação: sem isto o OpenAPI anuncia "200" (ele lê a assinatura, não o corpo do método).
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var created = await productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [RequireApiKey]
    public async Task<ActionResult<ProductResponse>> Update(
        string id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await productService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id}")]
    [RequireApiKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await productService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
