using Lkd.InjecaoDependencia.Api.Context;

namespace Lkd.InjecaoDependencia.Api.Web;

/// <summary>
/// Ponto ÚNICO que enriquece todo ProblemDetails da aplicação — o 404/400/500 do
/// <see cref="GlobalExceptionHandler"/>, o 401 do <see cref="ApiKeyFilter"/> e o 400 de validação do
/// <c>[ApiController]</c> (o <c>ProblemDetailsFactory</c> padrão também chama este callback).
/// </summary>
/// <remarks>
/// O <c>correlationId</c> agora vem do <see cref="RequestContext"/> (peça 2). Este callback é configurado
/// em <c>ProblemDetailsOptions</c> (singleton): não existe construtor para injetar nada, então o
/// <see cref="RequestContext"/> vem de <c>context.HttpContext.RequestServices</c> — o escopo da requisição.
/// </remarks>
public static class ProblemDetailsCustomization
{
    public static void Apply(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;
        var problem = context.ProblemDetails;

        // Sempre o path da requisição (mesmo critério do ProblemDetail do Spring).
        problem.Instance = httpContext.Request.Path.Value;

        // 400 do [ApiController]: o framework já preenche type/title/errors; só falta o detail.
        if (problem is HttpValidationProblemDetails && problem.Detail is null)
        {
            problem.Detail = ProblemTypes.ValidationDetail;
        }

        if (httpContext.RequestServices.GetService<RequestContext>() is { CorrelationId.Length: > 0 } requestContext)
        {
            problem.Extensions["correlationId"] = requestContext.CorrelationId;
        }
    }
}
