using Lkd.InjecaoDependencia.Api.Configuration;
using Lkd.InjecaoDependencia.Api.Context;
using Lkd.InjecaoDependencia.Api.Dtos;
using Lkd.InjecaoDependencia.Api.Lifetimes;
using Lkd.InjecaoDependencia.Api.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.InjecaoDependencia.Api.Controllers;

/// <summary>
/// Endpoints que deixam o comportamento do container VISÍVEL (peças 1, 2, 4 e 5).
/// </summary>
/// <remarks>
/// <para>
/// O controller é criado <b>a cada requisição</b> (o MVC usa <c>ActivatorUtilities</c> com o
/// <c>RequestServices</c>). Por isso o <see cref="TransientProbe"/> injetado aqui MUDA a cada chamada.
/// No Spring, o controller é <b>singleton</b>: o prototype injetado nele é criado uma vez só (a dependência
/// cativa) — compare o <c>transient.controller</c> nos dois repos.
/// </para>
/// <para>
/// O <see cref="IServiceProvider"/> recebido aqui é o do ESCOPO da requisição. Usá-lo para pedir serviços
/// é <b>service locator</b> — feito só para a demo do <c>transientFromProvider</c> (no Spring:
/// <c>ObjectProvider&lt;TransientProbe&gt;</c>). Em código de produção, prefira injeção pelo construtor
/// (ou um <c>Func&lt;T&gt;</c>/factory explícita).
/// </para>
/// </remarks>
[ApiController]
[Route("api/di")]
public sealed class DiController(
    SingletonProbe singletonProbe,
    ScopedProbe scopedProbe,
    TransientProbe transientProbe,
    LifetimeService lifetimeService,
    IServiceProvider serviceProvider,
    RequestContext requestContext) : ControllerBase
{
    public const string Stack = "aspnetcore-10";

    /// <summary>Peças 1 e 2: quem é a mesma instância, quem é nova, e o correlation id do RequestContext.</summary>
    [HttpGet("lifetimes")]
    public ActionResult<LifetimesResponse> GetLifetimes()
    {
        // Dois pedidos seguidos ao provider: transient = sempre uma instância nova.
        var first = serviceProvider.GetRequiredService<TransientProbe>();
        var second = serviceProvider.GetRequiredService<TransientProbe>();

        return Ok(new LifetimesResponse(
            Stack,
            requestContext.CorrelationId,
            Compare(singletonProbe.Id, lifetimeService.Singleton.Id),
            Compare(scopedProbe.Id, lifetimeService.Scoped.Id),
            Compare(transientProbe.Id, lifetimeService.Transient.Id),
            new ProviderComparison(first.Id, second.Id, first.Id == second.Id),
            new CreatedCounters(SingletonProbe.Created, ScopedProbe.Created, TransientProbe.Created)));
    }

    /// <summary>
    /// Peça 4: a cadeia REAL do decorator (nomes das classes das instâncias) e os contadores.
    /// </summary>
    /// <remarks>
    /// <c>[FromServices]</c> = injeção no PARÂMETRO da action: só esta action paga pela resolução.
    /// </remarks>
    [HttpGet("decorator")]
    public ActionResult<DecoratorResponse> GetDecorator(
        [FromServices] IProductRepository repository,
        [FromServices] RepositoryMetrics metrics)
    {
        var chain = new List<string>();
        IProductRepository? current = repository;
        while (current is not null)
        {
            chain.Add(current.GetType().Name);
            current = (current as CountingProductRepository)?.Inner;
        }

        return Ok(new DecoratorResponse(chain, metrics.Snapshot()));
    }

    /// <summary>Peça 5: os registros da aplicação no container (contrato, implementação, lifetime, chave).</summary>
    [HttpGet("registrations")]
    public ActionResult<RegistrationsResponse> GetRegistrations([FromServices] RegistrationCatalog catalog) =>
        Ok(new RegistrationsResponse(Stack, catalog.Services));

    private static ProbeComparison Compare(string controller, string service) =>
        new(controller, service, controller == service);
}
