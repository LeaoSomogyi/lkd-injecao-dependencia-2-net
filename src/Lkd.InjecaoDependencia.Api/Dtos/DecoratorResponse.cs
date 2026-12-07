using Lkd.InjecaoDependencia.Api.Repositories;

namespace Lkd.InjecaoDependencia.Api.Dtos;

/// <summary>
/// Resposta de <c>GET /api/di/decorator</c>:
/// <c>{ "chain": ["CountingProductRepository", "MongoProductRepository"], "calls": { "findAll": 0, ... } }</c>.
/// </summary>
public sealed record DecoratorResponse(IReadOnlyList<string> Chain, RepositoryCalls Calls);
