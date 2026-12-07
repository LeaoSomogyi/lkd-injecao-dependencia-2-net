using Lkd.InjecaoDependencia.Api.Configuration;
using Lkd.InjecaoDependencia.Api.Context;
using Lkd.InjecaoDependencia.Api.Lifetimes;
using Lkd.InjecaoDependencia.Api.Pricing;
using Lkd.InjecaoDependencia.Api.Services;
using Lkd.InjecaoDependencia.Api.Web;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------------
// Peça 5 — o container VALIDA o grafo no startup, em TODOS os ambientes.
//   ValidateScopes  → proíbe resolver scoped a partir do provider raiz (e, portanto, scoped
//                     "capturado" dentro de singleton): a dependência cativa vira ERRO.
//   ValidateOnBuild → monta (sem instanciar) a árvore de cada registro no Build(): se faltar um
//                     registro ou houver scoped dentro de singleton, a aplicação nem sobe.
// Em Development os dois já vêm ligados; em Production vêm DESLIGADOS. Aqui é sempre ligado.
// No Spring, o equivalente "de graça" é o refresh do contexto (falha se faltar um bean) —
// mas lá a dependência cativa (prototype dentro de singleton) passa em silêncio.
// ---------------------------------------------------------------------------------------------
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// Logging: IncludeScopes = true faz o "CorrelationId:..." aberto pelo CorrelationIdMiddleware
// (logger.BeginScope) aparecer em TODA linha de log da requisição — o equivalente do %X{...} do MDC.
builder.Logging.AddSimpleConsole(options =>
{
    options.IncludeScopes = true;
    options.SingleLine = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
});

// ---------------------------------------------------------------------------------------------
// Registro dos serviços. No .NET NÃO existe component scan: tudo que o container conhece está
// escrito aqui (ou num extension method AddXxx() chamado daqui). É o "BeanRegistrar" do .NET.
// ---------------------------------------------------------------------------------------------
builder.Services.AddControllers(options =>
{
    // Filtro GLOBAL do MVC; só cobra a chave onde houver [RequireApiKey] (igual ao post #1).
    options.Filters.AddService<ApiKeyFilter>();

    // Erros de validação com o nome JSON da propriedade ("name") e não o C# ("Name").
    options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
});
builder.Services.AddScoped<ApiKeyFilter>();

// ProblemDetails (RFC 9457) para tudo: exceções, 401 e 400 de validação.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Apply);
// PEGADINHA: AddExceptionHandler<T> registra o handler como SINGLETON — nada de scoped no construtor.
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection(AppOptions.SectionName));

// OpenAPI nativo (Microsoft.AspNetCore.OpenApi): título, esquema ApiKey e exemplos via transformers.
builder.Services.AddLkdOpenApi();

builder.Services.AddRequestContext();                        // peça 2: RequestContext (scoped)
builder.Services.AddLifetimeProbes();                        // peça 1: singleton / scoped / transient
builder.Services.AddMongo(builder.Configuration);            // IMongoClient / IMongoDatabase (singleton)
builder.Services.AddProductRepository();                     // peça 4: decorator por factory
builder.Services.AddPricingPolicies(builder.Configuration);  // peças 3 e 6: keyed services + if na config
builder.Services.AddApplicationClock();                      // bônus: TryAddSingleton(TimeProvider.System)
builder.Services.AddScoped<IProductService, ProductService>();

// Peça 5 — POR ÚLTIMO: uma "foto" do IServiceCollection para o /api/di/registrations.
// O IServiceCollection é só uma List<ServiceDescriptor>: dá para inspecionar antes do Build().
builder.Services.AddSingleton(new RegistrationCatalog(builder.Services.ToList()));

var app = builder.Build();

// ---------------------------------------------------------------------------------------------
// PIPELINE (o tema do post #1). A ordem de registro é a ordem de execução.
// ---------------------------------------------------------------------------------------------
app.UseExceptionHandler();

// Preenche o RequestContext (scoped) — recebido como PARÂMETRO do InvokeAsync, não no construtor.
app.UseMiddleware<CorrelationIdMiddleware>();

// Swagger UI em /swagger (só arquivos estáticos). Habilitado sempre: é um projeto de estudo.
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "v1");
    options.RoutePrefix = "swagger";
});

app.UseRouting();
app.MapControllers();

// Documento OpenAPI em /openapi/v1.json (endpoint de infraestrutura, não é Minimal API de negócio).
app.MapOpenApi();

app.Run();

/// <summary>
/// Expõe a classe Program (gerada pelos top-level statements) para o
/// <c>WebApplicationFactory&lt;Program&gt;</c> dos testes de integração.
/// </summary>
public partial class Program
{
}
