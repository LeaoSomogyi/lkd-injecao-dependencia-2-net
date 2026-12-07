using Lkd.InjecaoDependencia.Api.Context;
using Lkd.InjecaoDependencia.Api.Domain;
using Lkd.InjecaoDependencia.Api.Pricing;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.InjecaoDependencia.Api.Web;

/// <summary>
/// Tratamento global de exceções → ProblemDetails (RFC 9457). Equivalente ao <c>@RestControllerAdvice</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>PEGADINHA de DI:</b> <c>AddExceptionHandler&lt;T&gt;()</c> registra o handler como <b>singleton</b>.
/// Ele NÃO pode receber o <see cref="RequestContext"/> (scoped) no construtor — com <c>ValidateOnBuild</c>
/// a aplicação nem sobe. O jeito é pedir ao escopo da requisição:
/// <c>httpContext.RequestServices.GetRequiredService&lt;RequestContext&gt;()</c>.
/// No Spring, o <c>@RestControllerAdvice</c> (também singleton) recebe o <c>RequestContext</c> pelo
/// construtor: chega um proxy de escopo.
/// </para>
/// <para>
/// .NET 10: quando um <c>IExceptionHandler</c> retorna <c>true</c>, o middleware não emite o log padrão
/// da exceção — por isso o log é feito aqui.
/// </para>
/// </remarks>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Service locator consciente: o handler é singleton, o RequestContext é da requisição.
        var requestContext = httpContext.RequestServices.GetRequiredService<RequestContext>();

        // O logging scope do CorrelationIdMiddleware já fechou quando a exceção chega aqui: reabrimos.
        using (logger.BeginScope("CorrelationId:{CorrelationId}", requestContext.CorrelationId))
        {
            var problem = exception switch
            {
                ProductNotFoundException notFound => new ProblemDetails
                {
                    Type = ProblemTypes.NotFound,
                    Status = StatusCodes.Status404NotFound,
                    Title = "Product not found",
                    Detail = notFound.Message,
                },
                UnknownPricingPolicyException unknownPolicy => new ProblemDetails
                {
                    Type = ProblemTypes.BadRequest,
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Unknown pricing policy",
                    Detail = unknownPolicy.Message,
                },
                _ => new ProblemDetails
                {
                    Type = ProblemTypes.InternalServerError,
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Internal Server Error",
                    // Nunca vazar stack trace / mensagem interna para o cliente.
                    Detail = "An unexpected error occurred.",
                },
            };

            if (problem.Status == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Exceção não tratada em {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path.Value);
            }
            else
            {
                logger.LogWarning("{ExceptionType}: {Message}", exception.GetType().Name, exception.Message);
            }

            httpContext.Response.StatusCode = problem.Status!.Value;

            // O IProblemDetailsService escreve application/problem+json e aplica o
            // CustomizeProblemDetails (correlationId, instance) configurado no Program.cs.
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem,
                Exception = exception,
            });
        }
    }
}
