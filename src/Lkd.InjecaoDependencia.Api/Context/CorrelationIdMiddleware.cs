using System.Text.RegularExpressions;

namespace Lkd.InjecaoDependencia.Api.Context;

/// <summary>
/// Preenche o <see cref="RequestContext"/> (scoped) com o correlation id da requisição.
/// <list type="bullet">
///   <item>Lê <c>X-Correlation-Id</c>; se ausente ou fora de <c>^[A-Za-z0-9._-]{1,64}$</c>, gera um GUID
///   (mesma regra do repo Java).</item>
///   <item>Abre um <i>logging scope</i> — o equivalente do <c>MDC</c> do SLF4J.</item>
///   <item>Devolve o header em TODA resposta via <c>Response.OnStarting</c> (inclusive 4xx/5xx).</item>
/// </list>
/// </summary>
/// <remarks>
/// <para>
/// <b>PEGADINHA (o ponto da peça 2):</b> middleware convencional é criado UMA vez — na prática, é um
/// <b>singleton</b>. Por isso o construtor só recebe dependências singleton (<see cref="RequestDelegate"/>,
/// <see cref="ILogger{T}"/>). O <see cref="RequestContext"/> é <b>scoped</b> e chega como <b>parâmetro do
/// <c>InvokeAsync</c></b> (method injection): o ASP.NET Core resolve cada parâmetro extra a partir do
/// <c>HttpContext.RequestServices</c>, ou seja, do escopo da requisição.
/// </para>
/// <para>
/// Se você mover o <see cref="RequestContext"/> para o construtor, com <c>ValidateScopes</c> ligado a
/// aplicação quebra ao montar o pipeline com
/// <c>Cannot resolve scoped service '...RequestContext' from root provider.</c> Sem a validação, todas
/// as requisições compartilhariam o MESMO <see cref="RequestContext"/> — a dependência cativa.
/// </para>
/// <para>
/// No Spring, o <c>CorrelationIdFilter</c> recebe o <c>RequestContext</c> pelo construtor sem problema:
/// chega um proxy CGLIB, e o filtro só precisa rodar depois do <c>RequestContextFilter</c>.
/// </para>
/// </remarks>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context, RequestContext requestContext)
    {
        var correlationId = ResolveCorrelationId(context.Request.Headers[HeaderName].FirstOrDefault());
        requestContext.CorrelationId = correlationId;

        // OnStarting (e não Response.Headers[...] direto): o ExceptionHandlerMiddleware, que está POR FORA,
        // faz Response.Clear() ao tratar uma exceção e apagaria o header. Callbacks de OnStarting sobrevivem.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // Todo log emitido "dentro" deste using carrega o CorrelationId (IncludeScopes = true no Program.cs).
        using (logger.BeginScope("CorrelationId:{CorrelationId}", correlationId))
        {
            await next(context);
        }
    }

    private static string ResolveCorrelationId(string? incoming) =>
        incoming is not null && SafeCorrelationId().IsMatch(incoming)
            ? incoming
            : Guid.NewGuid().ToString(); // formato "d" (com hífens, minúsculo), igual ao UUID.randomUUID() do Java

    // \z (e não $): $ aceitaria um "\n" no fim; \z = fim absoluto, como o matches() do Java.
    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,64}\z")]
    private static partial Regex SafeCorrelationId();
}
