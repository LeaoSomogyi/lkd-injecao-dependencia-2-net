using Lkd.InjecaoDependencia.Api.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Lkd.InjecaoDependencia.Tests;

/// <summary>
/// Peça 5 — <c>ValidateScopes</c> + <c>ValidateOnBuild</c>: o lado "pronto" do .NET para a
/// dependência cativa. (No Spring isso não existe: o repo Java escreveu um <c>CaptiveDependencyDetector</c>.)
/// </summary>
public sealed class ContainerValidationTests
{
    /// <summary>Um singleton que "captura" um serviço por requisição — o erro clássico.</summary>
    public sealed class CapturingSingleton(RequestContext requestContext)
    {
        public RequestContext RequestContext => requestContext;
    }

    /// <summary>Um middleware convencional com o RequestContext no CONSTRUTOR (o jeito errado).</summary>
    public sealed class MiddlewareWithScopedInConstructor(RequestDelegate next, RequestContext requestContext)
    {
        public Task InvokeAsync(HttpContext context)
        {
            requestContext.CorrelationId = "nunca chega aqui";
            return next(context);
        }
    }

    private static ServiceCollection CaptiveGraph()
    {
        var services = new ServiceCollection();
        services.AddScoped<RequestContext>();
        services.AddSingleton<CapturingSingleton>();
        return services;
    }

    [Fact]
    public void ValidateOnBuild_refuses_scoped_inside_singleton_at_startup()
    {
        var services = CaptiveGraph();

        var exception = Assert.ThrowsAny<Exception>(() =>
            services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }));

        // O BuildServiceProvider junta os erros num AggregateException; lá dentro está o
        // InvalidOperationException com a mensagem que interessa.
        Assert.Contains(
            Flatten(exception).OfType<InvalidOperationException>(),
            e => e.Message.Contains("Cannot consume scoped service", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateScopes_alone_fails_on_the_first_resolution()
    {
        // Sem ValidateOnBuild a aplicação SOBE... e quebra na primeira vez que alguém pede o singleton.
        using var provider = CaptiveGraph()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });

        var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<CapturingSingleton>());
        Assert.Contains("Cannot consume scoped service", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_validation_the_captive_dependency_happens_silently()
    {
        // O padrão em Production (se você não ligar nada): o .NET também tem "cativa" — só não deixa passar
        // quando a validação está ligada. Duas "requisições" (escopos) enxergam o MESMO RequestContext.
        using var provider = CaptiveGraph().BuildServiceProvider();

        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();
        var fromRequest1 = scope1.ServiceProvider.GetRequiredService<CapturingSingleton>();
        var fromRequest2 = scope2.ServiceProvider.GetRequiredService<CapturingSingleton>();

        Assert.Same(fromRequest1.RequestContext, fromRequest2.RequestContext);
        Assert.NotSame(
            scope1.ServiceProvider.GetRequiredService<RequestContext>(),
            scope2.ServiceProvider.GetRequiredService<RequestContext>());
    }

    [Fact]
    public void Middleware_with_scoped_constructor_dependency_breaks_with_ValidateScopes()
    {
        // O UseMiddleware<T>() cria o middleware UMA vez, com ActivatorUtilities sobre o provider RAIZ.
        // É exatamente o que acontece aqui: scoped a partir da raiz => erro.
        using var provider = new ServiceCollection()
            .AddScoped<RequestContext>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        RequestDelegate next = _ => Task.CompletedTask;

        var exception = Assert.Throws<InvalidOperationException>(() =>
            ActivatorUtilities.CreateInstance<MiddlewareWithScopedInConstructor>(provider, next));
        Assert.Contains("Cannot resolve scoped service", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Scoped_inside_scoped_passes_validation()
    {
        // O conserto: quem depende de algo por requisição também vive por requisição.
        // (O grafo REAL da aplicação é validado em todos os outros testes: o Program.cs liga
        // ValidateOnBuild, e o WebApplicationFactory nem subiria com um erro.)
        var services = new ServiceCollection();
        services.AddRequestContext();
        services.AddScoped<CapturingSingleton>(); // mesmo tipo, mas agora SCOPED: sem cativa

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();

        Assert.Same(
            scope.ServiceProvider.GetRequiredService<RequestContext>(),
            scope.ServiceProvider.GetRequiredService<CapturingSingleton>().RequestContext);
    }

    private static IEnumerable<Exception> Flatten(Exception exception)
    {
        yield return exception;

        IEnumerable<Exception> children = exception switch
        {
            AggregateException aggregate => aggregate.InnerExceptions,
            { InnerException: { } single } => new[] { single },
            _ => Array.Empty<Exception>(),
        };

        foreach (var child in children)
        {
            foreach (var descendant in Flatten(child))
            {
                yield return descendant;
            }
        }
    }
}
