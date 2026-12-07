namespace Lkd.InjecaoDependencia.Api.Context;

/// <summary>
/// Peça 2 — serviço <b>por requisição</b> (<c>AddScoped</c>): guarda o correlation id da requisição corrente.
/// </summary>
/// <remarks>
/// <para>
/// Quem preenche é o <see cref="CorrelationIdMiddleware"/>; quem lê são o controller, o
/// <c>GlobalExceptionHandler</c> e a customização de ProblemDetails.
/// </para>
/// <para>
/// No Spring, o mesmo objeto é <c>@Component @RequestScope</c> e pode ser injetado por construtor até em
/// singletons, porque o Spring injeta um <b>proxy</b> que resolve o alvo da requisição corrente. No .NET
/// não há proxy: um singleton que precise dele pede ao <c>HttpContext.RequestServices</c> (ou recebe como
/// parâmetro de método, como o middleware faz).
/// </para>
/// </remarks>
public sealed class RequestContext
{
    /// <summary>Preenchido UMA vez por requisição, logo no início do pipeline.</summary>
    public string CorrelationId { get; set; } = string.Empty;
}
