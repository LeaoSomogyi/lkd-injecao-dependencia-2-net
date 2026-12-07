namespace Lkd.InjecaoDependencia.Api.Dtos;

/// <summary>Resposta de <c>GET /api/di/registrations</c>.</summary>
public sealed record RegistrationsResponse(string Stack, IReadOnlyList<ServiceRegistration> Services);

/// <summary>
/// Um registro do container. <c>lifetime</c>: <c>singleton</c> | <c>scoped</c> | <c>transient</c>.
/// <c>name</c>: a chave, se for keyed service; senão <c>null</c> (no Spring, todo bean tem nome).
/// </summary>
public sealed record ServiceRegistration(string Contract, string Implementation, string Lifetime, string? Name);
