# lkd-injecao-dependencia-2-net — Injeção de dependência no ASP.NET Core 10

[![CI](https://github.com/LeaoSomogyi/lkd-injecao-dependencia-2-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-injecao-dependencia-2-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #2: injeção de dependência**.

Os dois frameworks têm um container de DI no centro, com filosofias opostas. No **Spring**, todo bean tem **nome**, o
padrão é **singleton** e o container resolve "mágicas" (proxies de escopo, `Map<String, T>`, `ObjectProvider`). No
**ASP.NET Core**, o container é **mínimo e explícito**: você escolhe o lifetime em cada registro, o container **valida o
grafo no startup**, e o que não existe nele (decorator, registro condicional) você monta à mão, em C# comum.

- Este repo (.NET 10): <https://github.com/LeaoSomogyi/lkd-injecao-dependencia-2-net>
- Repo irmão (Java 25 / Spring Boot 4.2): <https://github.com/LeaoSomogyi/lkd-injecao-dependencia-2-java>
- Repo central da série: <https://github.com/LeaoSomogyi/lkd-java-vs-net-posts>

---

## Sumário

1. [O que este repo demonstra](#1-o-que-este-repo-demonstra)
2. [Arquitetura](#2-arquitetura)
3. [Como rodar](#3-como-rodar)
4. [Tour pelo código](#4-tour-pelo-código)
5. [Pegadinhas](#5-pegadinhas)
6. [Lado a lado com o Spring Boot](#6-lado-a-lado-com-o-spring-boot)
7. [Testes](#7-testes)
8. [Performance (k6)](#8-performance-k6)
9. [Estrutura de pastas](#9-estrutura-de-pastas)
10. [Licença](#10-licença)

---

## 1. O que este repo demonstra

Seis peças, cada uma com um endpoint que deixa o comportamento do container **visível**:

1. **Lifetimes** (`AddSingleton` / `AddScoped` / `AddTransient`) e a **dependência cativa** —
   `GET /api/di/lifetimes` compara a instância que o controller recebeu com a que o `LifetimeService` recebeu, entre
   duas requisições.
2. **Serviço por requisição**: um `RequestContext` **scoped** com o correlation id, preenchido por um middleware que o
   recebe como **parâmetro do `InvokeAsync`** (e não no construtor) e lido por peças **singleton**
   (`IExceptionHandler`, customização do ProblemDetails) via `HttpContext.RequestServices`.
3. **Várias implementações da mesma interface**: políticas de preço registradas como **keyed services**,
   `[FromKeyedServices("regular")]` no construtor e `GetKeyedService<T>(chave)` em runtime —
   `GET /api/products/{id}/price?policy=black-friday`.
4. **Decorator** de repository montado **à mão por factory** (sem Scrutor): `CountingProductRepository` conta as
   chamadas e delega para o `MongoProductRepository` — `GET /api/di/decorator`.
5. **Registro programático e introspecção do container**: extension methods `AddXxx()` sobre `IServiceCollection`,
   uma "foto" dos `ServiceDescriptor` em `GET /api/di/registrations`, e **`ValidateScopes` + `ValidateOnBuild`
   ligados em todos os ambientes** (scoped dentro de singleton = a aplicação não sobe).
6. **Registro condicional por configuração**: a política `black-friday` só existe no container se
   `App:Pricing:BlackFriday:Enabled` for `true` — um **`if` em C#** dentro do `AddPricingPolicies` (o .NET não tem
   `@ConditionalOnProperty`). Bônus: **`TryAddSingleton(TimeProvider.System)`**, o `@ConditionalOnMissingBean` do .NET.

Além disso (herdado do post #1): CRUD com **MVC + Repository** sobre o MongoDB (documento **idêntico** ao do Spring
Data), **ProblemDetails (RFC 9457)** com `correlationId` em toda resposta de erro, API key nas operações de escrita,
**Swagger/OpenAPI** nativo, **Central Package Management**, testes com `WebApplicationFactory<Program>` e k6.

## 2. Arquitetura

### Camadas (com o decorator)

```mermaid
flowchart LR
    Client([Cliente HTTP])

    subgraph Pipeline["Pipeline ASP.NET Core"]
        direction LR
        EH[ExceptionHandler<br/>GlobalExceptionHandler]
        CID[CorrelationIdMiddleware<br/>preenche o RequestContext]
        MVC[MVC<br/>ApiKeyFilter]
    end

    subgraph App["Aplicação"]
        PC[ProductsController]
        DC[DiController]
        PS[ProductService]
        PR[PricingService]
        IR[(IProductRepository)]
        CR[CountingProductRepository<br/>decorator]
        MR[MongoProductRepository<br/>chave 'mongoProductRepository']
    end

    DB[(MongoDB<br/>lkd.products)]

    Client --> EH --> CID --> MVC --> PC & DC
    PC --> PS & PR
    PS --> IR
    PR --> IR
    IR -. "sem chave = decorator" .-> CR
    CR -- delega --> MR --> DB
```

`Controller → Service → IProductRepository`. Quem pede `IProductRepository` **sem chave** recebe o decorator; o
decorator recebe o repository Mongo **pela chave** `"mongoProductRepository"` — o paralelo exato do
`@Primary` + `@Qualifier("mongoProductRepository")` do repo Java.

### Grafo de dependências (quem recebe o quê, com o lifetime)

```mermaid
flowchart TD
    DiController["DiController<br/>(por requisição, ActivatorUtilities)"]
    ProductsController["ProductsController<br/>(por requisição)"]
    LifetimeService["LifetimeService<br/>scoped"]
    SingletonProbe["SingletonProbe<br/>singleton"]
    ScopedProbe["ScopedProbe<br/>scoped"]
    TransientProbe["TransientProbe<br/>transient"]
    RequestContext["RequestContext<br/>scoped"]
    SP["IServiceProvider<br/>(do escopo da requisição)"]
    ProductService["IProductService → ProductService<br/>scoped"]
    PricingService["PricingService<br/>scoped"]
    Policies["IPricingPolicy<br/>keyed singleton: regular, clearance, black-friday*"]
    Catalog["PricingCatalog<br/>singleton (instância)"]
    Repo["IProductRepository → CountingProductRepository<br/>scoped (factory)"]
    Mongo["IProductRepository 'mongoProductRepository' → MongoProductRepository<br/>keyed scoped"]
    Metrics["RepositoryMetrics<br/>singleton"]
    Db["IMongoDatabase / IMongoClient<br/>singleton (factory)"]
    Clock["TimeProvider<br/>singleton (TryAdd)"]
    Middleware["CorrelationIdMiddleware<br/>(singleton de fato)"]
    Handler["GlobalExceptionHandler<br/>singleton"]

    DiController --> SingletonProbe & ScopedProbe & TransientProbe & LifetimeService & SP & RequestContext
    LifetimeService --> SingletonProbe & ScopedProbe & TransientProbe
    ProductsController --> ProductService & PricingService
    ProductService --> Repo & Clock
    PricingService -- "[FromKeyedServices] regular + GetKeyedService(chave)" --> Policies
    PricingService --> SP & Catalog & Repo
    Repo --> Mongo & Metrics
    Mongo --> Db
    Middleware -. "parâmetro do InvokeAsync" .-> RequestContext
    Handler -. "RequestServices.GetRequiredService" .-> RequestContext
```

`*` `black-friday` só é registrada se a configuração ligar a campanha (peça 6).

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2). Não precisa ter o .NET SDK instalado para subir a aplicação.

```bash
docker compose up --build
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento OpenAPI em <http://localhost:8082/openapi/v1.json>)
- MongoDB: `localhost:27017` (se a porta estiver ocupada, por exemplo pelo compose do repo Java, use
  `MONGO_PORT=27018 docker compose up --build`)
- API key padrão: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.InjecaoDependencia.Api`
> (sobe em <http://localhost:8082> pelo `launchSettings.json`).

### Testando pelo Swagger

1. Abra <http://localhost:8082/swagger> e clique em **Authorize**.
2. Informe `lkd-demo-key` (header `X-Api-Key`), confirme em **Authorize** e feche a janela.
3. Em **POST /api/products**, clique em **Try it out** → **Execute**: o corpo de exemplo já vem preenchido (`201`).

### Exemplos com `curl`

```bash
BASE=http://localhost:8082
KEY=lkd-demo-key

# Health
curl -s $BASE/health
# {"status":"UP"}

# --- Peças 1 e 2: lifetimes + RequestContext. Chame DUAS vezes e compare. ---------------------
curl -s -H "X-Correlation-Id: demo-1" $BASE/api/di/lifetimes
curl -s $BASE/api/di/lifetimes
```

Duas chamadas seguidas (ids ilustrativos):

```json
{ "stack": "aspnetcore-10", "requestId": "demo-1",
  "singleton": { "controller": "1a2b3c4d", "service": "1a2b3c4d", "same": true },
  "scoped":    { "controller": "9f8e7d6c", "service": "9f8e7d6c", "same": true },
  "transient": { "controller": "aa11bb22", "service": "cc33dd44", "same": false },
  "transientFromProvider": { "first": "ee55ff66", "second": "0011aabb", "same": false },
  "created": { "singleton": 1, "scoped": 1, "transient": 4 } }

{ "stack": "aspnetcore-10", "requestId": "0b6f3c1e-4a1d-4c55-9a43-2b9d3f0c8e71",
  "singleton": { "controller": "1a2b3c4d", "service": "1a2b3c4d", "same": true },
  "scoped":    { "controller": "5e6f7a8b", "service": "5e6f7a8b", "same": true },
  "transient": { "controller": "77aa88bb", "service": "99cc00dd", "same": false },
  "transientFromProvider": { "first": "12ab34cd", "second": "56ef78ab", "same": false },
  "created": { "singleton": 1, "scoped": 2, "transient": 8 } }
```

| Campo | O que muda entre as chamadas | Por quê |
|---|---|---|
| `singleton` | nada | uma instância para a aplicação inteira |
| `scoped` | muda; `same: true` dentro da requisição | uma instância por requisição, compartilhada por controller e service |
| `transient.controller` | **muda** | o controller nasce a cada requisição (no Spring, **não muda**: ver [peça 1 no lado a lado](#6-lado-a-lado-com-o-spring-boot)) |
| `created.transient` | **+4** por requisição | controller (1) + `LifetimeService` (1) + provider (2). No Spring: +2 |
| `requestId` | o header recebido, ou um GUID novo | o `RequestContext` scoped preenchido pelo middleware |

```bash
# --- CRUD ------------------------------------------------------------------------------------
# Criar produto (com API key) -> 201 + Location
curl -i -X POST $BASE/api/products \
  -H "Content-Type: application/json" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'

# Criar SEM API key -> 401 ProblemDetails ("Missing X-Api-Key header.") com correlationId
curl -i -X POST $BASE/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'

# Corpo inválido -> 400 com "errors" em camelCase
curl -i -X POST $BASE/api/products \
  -H "Content-Type: application/json" -H "X-Api-Key: $KEY" \
  -d '{"name":"","sku":"","price":0,"stock":-1}'

ID=$(curl -s $BASE/api/products | jq -r '.[0].id')   # ou copie o id do POST
curl -s $BASE/api/products
curl -s $BASE/api/products/$ID
curl -i $BASE/api/products/000000000000000000000000      # 404 ProblemDetails
curl -i -X PUT $BASE/api/products/$ID \
  -H "Content-Type: application/json" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado Mecânico","sku":"KB-001","price":349.90,"stock":5}'

# --- Peça 3: várias implementações (keyed services) -----------------------------------------
curl -s "$BASE/api/products/$ID/price?policy=black-friday"
# {"productId":"...","policy":"black-friday","basePrice":199.90,"discountPercent":30,"finalPrice":139.93}
curl -s "$BASE/api/products/$ID/price?policy=clearance"   # 50% -> 99.95
curl -s "$BASE/api/products/$ID/price"                    # sem policy -> regular (0%)
curl -s "$BASE/api/products/$ID/price?policy=natal"       # 400
# {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Unknown pricing policy","status":400,
#  "detail":"Pricing policy 'natal' does not exist. Available: black-friday, clearance, regular.",
#  "instance":"/api/products/.../price","traceId":"00-...","correlationId":"..."}

# --- Peça 4: decorator ------------------------------------------------------------------------
curl -s $BASE/api/di/decorator
# {"chain":["CountingProductRepository","MongoProductRepository"],
#  "calls":{"findAll":2,"findById":5,"insert":1,"update":1,"deleteById":0}}

# --- Peça 5: registros do container -----------------------------------------------------------
curl -s $BASE/api/di/registrations | jq '.services[] | select(.contract == "IPricingPolicy" or .contract == "IProductRepository")'
# {"contract":"IPricingPolicy","implementation":"BlackFridayPricingPolicy","lifetime":"singleton","name":"black-friday"}
# ...
# {"contract":"IProductRepository","implementation":"CountingProductRepository","lifetime":"scoped","name":null}
# {"contract":"IProductRepository","implementation":"MongoProductRepository","lifetime":"scoped","name":"mongoProductRepository"}

# Remover -> 204
curl -i -X DELETE $BASE/api/products/$ID -H "X-Api-Key: $KEY"
```

### Peça 6: ligando e desligando a Black Friday

A campanha vem **ligada** no `appsettings.json` e no compose. Para desligar, sem mudar código (o **mesmo comando** nos
dois repos; o compose traduz para `App__Pricing__BlackFriday__Enabled` aqui e `APP_PRICING_BLACK_FRIDAY_ENABLED` no Java):

```bash
BLACK_FRIDAY_ENABLED=false docker compose up -d app

curl -s "$BASE/api/products/$ID/price?policy=black-friday" | jq .detail
# "Pricing policy 'black-friday' does not exist. Available: clearance, regular."
curl -s $BASE/api/di/registrations | jq '[.services[].name]'   # sem "black-friday"

docker compose up -d app   # religa (o padrão é true)
```

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| Registro + validação | [`Program.cs`](src/Lkd.InjecaoDependencia.Api/Program.cs) | `UseDefaultServiceProvider` com `ValidateScopes`/`ValidateOnBuild`, chamadas `AddXxx()` e a foto do container |
| 1. Sondas | [`Lifetimes/*Probe.cs`](src/Lkd.InjecaoDependencia.Api/Lifetimes) | Id de 8 hex + contador estático de instâncias |
| 1. Registro dos lifetimes | [`LifetimeServiceCollectionExtensions.cs`](src/Lkd.InjecaoDependencia.Api/Lifetimes/LifetimeServiceCollectionExtensions.cs) | `AddSingleton` / `AddScoped` / `AddTransient` |
| 1. Service | [`LifetimeService.cs`](src/Lkd.InjecaoDependencia.Api/Lifetimes/LifetimeService.cs) | Scoped, recebe as três sondas |
| 1, 4, 5. Endpoints | [`DiController.cs`](src/Lkd.InjecaoDependencia.Api/Controllers/DiController.cs) | `/lifetimes`, `/decorator`, `/registrations`; `IServiceProvider` como service locator (só demo) e `[FromServices]` na action |
| 2. Contexto por requisição | [`RequestContext.cs`](src/Lkd.InjecaoDependencia.Api/Context/RequestContext.cs) | Scoped, guarda o correlation id |
| 2. Quem preenche | [`CorrelationIdMiddleware.cs`](src/Lkd.InjecaoDependencia.Api/Context/CorrelationIdMiddleware.cs) | `InvokeAsync(HttpContext, RequestContext)`: method injection |
| 2. Consumidores singleton | [`GlobalExceptionHandler.cs`](src/Lkd.InjecaoDependencia.Api/Web/GlobalExceptionHandler.cs), [`ProblemDetailsCustomization.cs`](src/Lkd.InjecaoDependencia.Api/Web/ProblemDetailsCustomization.cs) | Pegam o `RequestContext` em `HttpContext.RequestServices` |
| 3 e 6. Registro das políticas | [`PricingServiceCollectionExtensions.cs`](src/Lkd.InjecaoDependencia.Api/Pricing/PricingServiceCollectionExtensions.cs) | `AddKeyedSingleton` + o `if` da Black Friday + `PricingCatalog` |
| 3. Escolha por chave | [`PricingService.cs`](src/Lkd.InjecaoDependencia.Api/Pricing/PricingService.cs) | `[FromKeyedServices("regular")]` + `GetKeyedService<IPricingPolicy>(key)` |
| 3. Endpoint | [`ProductsController.cs`](src/Lkd.InjecaoDependencia.Api/Controllers/ProductsController.cs) | `GET /api/products/{id}/price?policy=` (e o CRUD) |
| 4. Decorator | [`CountingProductRepository.cs`](src/Lkd.InjecaoDependencia.Api/Repositories/CountingProductRepository.cs), [`RepositoryMetrics.cs`](src/Lkd.InjecaoDependencia.Api/Repositories/RepositoryMetrics.cs) | Conta e delega; contadores singleton |
| 4. Montagem do decorator | [`RepositoryServiceCollectionExtensions.cs`](src/Lkd.InjecaoDependencia.Api/Configuration/RepositoryServiceCollectionExtensions.cs) | Miolo keyed + factory (método com retorno concreto) |
| 5. Introspecção | [`RegistrationCatalog.cs`](src/Lkd.InjecaoDependencia.Api/Configuration/RegistrationCatalog.cs) | Lê os `ServiceDescriptor` (inclusive keyed e factory) e filtra os da aplicação |
| 6. Bônus `TryAdd` | [`ClockServiceCollectionExtensions.cs`](src/Lkd.InjecaoDependencia.Api/Configuration/ClockServiceCollectionExtensions.cs) | `TryAddSingleton(TimeProvider.System)` |
| Mongo | [`MongoServiceCollectionExtensions.cs`](src/Lkd.InjecaoDependencia.Api/Configuration/MongoServiceCollectionExtensions.cs), [`MongoProductRepository.cs`](src/Lkd.InjecaoDependencia.Api/Repositories/MongoProductRepository.cs) | `IMongoClient`/`IMongoDatabase` singleton; repository keyed scoped |
| OpenAPI | [`OpenApiExtensions.cs`](src/Lkd.InjecaoDependencia.Api/Configuration/OpenApiExtensions.cs) | Transformers: info, esquema `ApiKey` só em `[RequireApiKey]`, exemplos |
| Testes | [`tests/Lkd.InjecaoDependencia.Tests`](tests/Lkd.InjecaoDependencia.Tests) | `WebApplicationFactory<Program>` + fake por baixo do decorator |

## 5. Pegadinhas

### 1. Scoped no construtor de middleware quebra no startup

Middleware convencional (`UseMiddleware<T>()`) é criado **uma vez**, com o provider **raiz**: na prática, é um
singleton. Com o `RequestContext` no construtor e `ValidateScopes` ligado, a aplicação quebra ao montar o pipeline:

```text
System.InvalidOperationException: Cannot resolve scoped service
'Lkd.InjecaoDependencia.Api.Context.RequestContext' from root provider.
```

Sem a validação, seria pior: **todas** as requisições compartilhariam o mesmo `RequestContext`. A saída é receber o
serviço scoped como **parâmetro do `InvokeAsync`** (o ASP.NET Core resolve cada parâmetro extra a partir do
`HttpContext.RequestServices`), ou usar `IMiddleware` (ativado por requisição via DI):

```csharp
public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, RequestContext requestContext) { ... }
}
```

No Spring, o `CorrelationIdFilter` recebe o `RequestContext` pelo construtor sem drama: chega um **proxy CGLIB** que
resolve o alvo da requisição corrente.

### 2. `IExceptionHandler` é singleton

`AddExceptionHandler<T>()` registra o handler como **singleton**. Com `RequestContext` no construtor, o
`ValidateOnBuild` derruba a aplicação (`Cannot consume scoped service ... from singleton ...`). O handler pede ao
escopo da requisição: `httpContext.RequestServices.GetRequiredService<RequestContext>()`. O mesmo vale para o
`CustomizeProblemDetails`, que é um callback em `ProblemDetailsOptions` (singleton) e usa `context.HttpContext.RequestServices`.

### 3. "Último registro vence" (o `@Primary` implícito)

`GetService<IProductRepository>()` devolve o **último** registro sem chave; `GetServices<IProductRepository>()`
(`IEnumerable<T>`) devolve **todos**. É isso que os testes usam para trocar o relógio (`AddSingleton<TimeProvider>`
depois do `Program.cs`). No Spring, dois beans do mesmo tipo sem `@Primary`/`@Qualifier` são **erro no startup**
(`NoUniqueBeanDefinitionException`); aqui, a ordem decide em silêncio.

### 4. Keyed services são "invisíveis" para quem pede sem chave

`GetServices<IPricingPolicy>()` (sem chave) devolve **vazio**: registros keyed não entram no `IEnumerable<T>` comum, e o
container não lista as chaves que conhece. Por isso as chaves efetivamente registradas ficam num `PricingCatalog`
montado pelo próprio `AddPricingPolicies`. No Spring, `Map<String, PricingPolicy>` resolve isso de graça.
E **não** use `KeyedService.AnyKey` para "listar tudo": no .NET 10 o comportamento mudou (`GetKeyedService(AnyKey)`
passou a lançar `InvalidOperationException` e `GetKeyedServices(AnyKey)` deixou de devolver os registros feitos com
`AnyKey`). Veja a [nota de breaking change](https://learn.microsoft.com/dotnet/core/compatibility/extensions/10.0/getkeyedservice-anykey).

### 5. Sem decorator nativo — e a factory esconde a implementação

O container padrão não tem `Decorate<,>()`. O [Scrutor](https://github.com/khellang/Scrutor) tem; aqui o decorator é
uma factory à mão:

```csharp
services.AddSingleton<RepositoryMetrics>();
services.AddKeyedScoped<IProductRepository, MongoProductRepository>("mongoProductRepository");
services.AddScoped<IProductRepository>(CreateCountingRepository);

static CountingProductRepository CreateCountingRepository(IServiceProvider sp) =>
    new(sp.GetRequiredKeyedService<IProductRepository>("mongoProductRepository"),
        sp.GetRequiredService<RepositoryMetrics>());
```

Efeito colateral: com factory, `ServiceDescriptor.ImplementationType` é `null`. Para o `/api/di/registrations` saber
que é um `CountingProductRepository`, a factory é um **método com retorno concreto** (e não uma lambda
`sp => new ...`, cujo tipo de retorno seria `IProductRepository`): o catálogo lê
`ImplementationFactory.Method.ReturnType`. E por que o miolo é **keyed** e não `AddScoped<MongoProductRepository>()`?
Porque assim o decorator depende de "um `IProductRepository` com a chave X": nos testes basta registrar o fake em memória
com a mesma chave, e a cadeia vira `CountingProductRepository → InMemoryProductRepository` sem mexer no decorator.

### 6. Ler `ImplementationType` de um registro keyed **lança exceção**

Em um `ServiceDescriptor` keyed, `ImplementationType`, `ImplementationInstance` e `ImplementationFactory` lançam
`InvalidOperationException`. Quem inspeciona o container precisa olhar `IsKeyedService` e usar `KeyedImplementationType`,
`KeyedImplementationInstance` e `KeyedImplementationFactory` (ver `RegistrationCatalog`).

### 7. Configuração lida no registro: o teste precisa entregá-la **antes**

O `if` do `AddPricingPolicies` lê `IConfiguration` enquanto o `IServiceCollection` é montado (não dá para usar
`IOptions<T>` aqui: o provider ainda nem existe). No `WebApplicationFactory`, use
`builder.UseSetting("App:Pricing:BlackFriday:Enabled", "false")`: as configurações do host chegam ao
`WebApplication.CreateBuilder(args)` como argumentos de linha de comando, a tempo. `ConfigureAppConfiguration` é
aplicado no `Build()`, tarde demais para um valor lido durante o registro. No Java, o
`ApplicationContextRunner().withPropertyValues(...)` resolve isso de forma declarativa.

### 8. `ValidateOnBuild` não executa factories e não enxerga transient cativo

A validação monta a árvore **pelos construtores**; registros por factory (`IMongoClient`, o decorator) não são
executados — por isso a aplicação sobe sem conectar no Mongo. E ela só olha **scoped**: um `transient` injetado num
singleton passa sem aviso (é a mesma "cativa" do Spring). Por isso o `LifetimeService` é scoped aqui; se fosse
singleton, a aplicação nem subiria (ele recebe o `ScopedProbe`).

### 9. Lições do post #1 já aplicadas

OpenAPI com `OpenApiSecuritySchemeReference(..., context.Document)` (sem o documento, o JSON sai `"security": [{}]`),
números sem `["integer","string"]`, `[ProducesResponseType]` 201/204, só `application/json`, `Examples` em vez de
`Example` e modelos em `Microsoft.OpenApi` (2.x). E a diferença intencional do post #1 continua: POST **sem chave** e
com **corpo inválido** dá **400** aqui e **401** no Spring (ordem dos filtros do MVC).

## 6. Lado a lado com o Spring Boot

| Conceito | ASP.NET Core 10 (este repo) | Spring Boot 4.2 (repo Java) |
|---|---|---|
| Lifetimes | `AddSingleton` / `AddScoped` / `AddTransient` (escolhido em cada registro) | `singleton` (padrão) / `@RequestScope` / `@Scope("prototype")` |
| Lifetime do controller | por requisição (não registrado no container; `ActivatorUtilities`) | singleton |
| Lifetime dos services (convenção) | scoped | singleton |
| Scoped consumido por singleton | proibido (`ValidateScopes`); peça por `RequestServices` ou parâmetro de método | permitido: o container injeta um **proxy** de escopo |
| "Um novo a cada vez" | `IServiceProvider.GetRequiredService<T>()` / `Func<T>` | `ObjectProvider<T>.getObject()` / `@Lookup` |
| Várias implementações | keyed services (`AddKeyedSingleton<I, T>("chave")`) | nome do bean + `Map<String, T>` |
| Escolher uma específica | `[FromKeyedServices("regular")]` | `@Qualifier("regular")` |
| Implementação padrão | "último registro vence" | `@Primary` |
| Decorator | factory à mão (ou Scrutor) | `@Bean @Primary` + `@Qualifier` |
| Registro programático | extension methods `AddXxx()` em `IServiceCollection` | `BeanRegistrar` (Spring 7) / `@Bean` |
| Validação do grafo | `ValidateOnBuild` + `ValidateScopes` | refresh do contexto (+ `allow-circular-references=false`) |
| Registro condicional por config | `if (configuration.GetValue(...))` no `AddXxx()` | `@ConditionalOnProperty` |
| Registro só se não existir | `TryAdd*` | `@ConditionalOnMissingBean` |
| Registro por ambiente | `if (builder.Environment.IsDevelopment())` | `@Profile("dev")` |
| Detecção da dependência cativa | **pronta**: `ValidateScopes` | **à mão**: `CaptiveDependencyDetector` (só nos testes) |
| Introspecção | `IServiceCollection` (lista de `ServiceDescriptor`) | `ConfigurableListableBeanFactory` |
| Nome do registro | só keyed tem chave | todo bean tem nome |
| Trocar dependência no teste | `ConfigureTestServices` (último vence) | `@MockitoBean` / bean de teste |

### Peça 1, lado a lado: o `transient.controller`

| | ASP.NET Core | Spring Boot |
|---|---|---|
| `transient.controller` entre duas chamadas | **muda** | **não muda** (cativa) |
| `created.transient` por chamada | +4 | +2 |
| Por quê | controller e `LifetimeService` nascem a cada requisição | controller e `LifetimeService` são singleton: o prototype é criado uma vez, na injeção |

### O que o .NET não tem pronto (e tudo bem)

- **Registro condicional por configuração.** Não existe `@ConditionalOnProperty`: o condicional é um `if` em C# dentro
  do `AddPricingPolicies`, avaliado uma vez na montagem do container. É explícito, fácil de depurar com breakpoint e
  não depende de convenção, mas a configuração precisa existir **antes** do registro (pegadinha 7).
  `Microsoft.FeatureManagement` existe, mas resolve **outro** problema: feature flag em runtime, com o serviço sempre
  registrado.
- **Decorator.** Não existe `@Primary` + `@Qualifier` declarativo: o decorator é uma factory de 4 linhas (ou o Scrutor).
  Em troca, a cadeia fica escrita num lugar só.

> E o contrário: o Spring **não** detecta a dependência cativa (prototype dentro de singleton passa em silêncio). O repo
> Java escreveu um `CaptiveDependencyDetector` à mão; aqui é uma linha no `Program.cs` (`ValidateScopes`). Veja
> "O que o Spring não tem pronto (e tudo bem)" no [repo irmão](https://github.com/LeaoSomogyi/lkd-injecao-dependencia-2-java).

## 7. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Os testes ficam em [`tests/Lkd.InjecaoDependencia.Tests`](tests/Lkd.InjecaoDependencia.Tests) e sobem a API **inteira**
com `WebApplicationFactory<Program>` (o `Program.cs` real, com `ValidateOnBuild` ligado). O que encosta no Mongo sai do
container (`IMongoClient`, `IMongoDatabase` e o repository keyed), e um fake em memória entra **por baixo do decorator**,
com a mesma chave. Nenhum Mongo é necessário. Cobrem:

- **Peça 1:** singleton estável, scoped por requisição, `transient.controller` **mudando** entre requisições (o oposto
  do Java) e exatamente **4 transients** criados por chamada;
- **Peça 2:** `RequestContext` recebendo o header, correlation id inseguro trocado por GUID, header e `correlationId`
  em 4xx;
- **Peça 3:** 30% → `139.93`, 50% → `99.95`, padrão `regular`, 400 com a mensagem exata e validação da política
  **antes** da busca do produto;
- **Peça 4:** cadeia `CountingProductRepository → InMemoryProductRepository` e cada operação contada;
- **Peça 5:** `/registrations` com os 3 lifetimes, chaves só nos keyed, a implementação do decorator e a ordenação;
  `ValidateOnBuild` recusando scoped dentro de singleton, `ValidateScopes` sozinho falhando na primeira resolução, a
  cativa acontecendo **em silêncio** sem validação, e o middleware com scoped no construtor quebrando;
- **Peça 6:** com `UseSetting("App:Pricing:BlackFriday:Enabled", "false")`, 400 com `Available: clearance, regular.` e
  `black-friday` fora do `/registrations`; o `if` testado direto num `ServiceCollection` (chave ausente, `false` e `true`);
  `TryAddSingleton` recuando quando um relógio foi registrado antes;
- a factory subindo **sem `IMongoClient`**; CRUD, validação, API key e ProblemDetails; Swagger/OpenAPI.

Os testes rodam em série (`DisableTestParallelization`): as sondas usam contadores **estáticos**, e em paralelo um
teste enxergaria instâncias criadas por outro.

> O build da imagem Docker **não** roda os testes.

## 8. Performance (k6)

O script [`perf/load.js`](perf/load.js) é **idêntico** nos repos Java e .NET (só muda o ambiente). O objetivo é medir o
**custo da resolução de dependências por requisição**, não fazer benchmark definitivo:

1. **setup**: espera o `/health`, cria 50 produtos (com API key) e descobre a stack pelo `/api/di/lifetimes`;
2. **cenário** `constant-vus`: 50 VUs por 30 s fazendo, a cada iteração:
   - `GET /api/products/{id}` (passa pelo decorator, scoped, criado por factory);
   - `GET /api/products/{id}/price?policy=...` com uma política aleatória (resolução **por chave**);
   - `GET /api/di/lifetimes` (cria 1 scoped + 4 transients por chamada aqui; 2 transients no Java);
3. **thresholds**: `p(95) < 250 ms` por endpoint e menos de 1% de erros;
4. **handleSummary**: grava `perf/results/summary-aspnetcore-10.json`.

```bash
# com a API já de pé (docker compose up --build), em outro terminal:
docker compose --profile perf run --rm k6
```

Como ler: **p(50)** é a experiência típica; **p(95)/p(99)** mostram a cauda (GC, pool de threads, I/O). Compare
`endpoint:lifetimes` (sem banco: só DI e serialização) com `endpoint:get-product` (DI + Mongo). Rode **duas vezes**: a
primeira inclui warmup (JIT, tiered compilation, pool de conexões). `cpus: "2"` e `mem_limit: 1g` são iguais nos dois
composes. O `textSummary` vem do jslib do k6, então o container precisa de internet.

### Resultados

Medido em 10/12/2026 num Apple M5 (10 núcleos, 16 GB), macOS 27.2.1, Docker 29.9.3 (VM com ~8 GB), ASP.NET Core 10.0.16, MongoDB 8.3.17, k6 2.4.0, notebook na tomada.

**Rodada fria e rodada quente** (uma medição de cada, no mesmo container, banco zerado antes da fria; latências em ms; `req/s` é por endpoint):

| Cenário | Endpoint | avg | p50 | p95 | p99 | req/s |
|---|---|---|---|---|---|---|
| Frio | `GET /api/products/{id}` | 1,25 | 0,87 | 2,60 | 6,99 | 14.589 |
| Frio | `GET /api/products/{id}/price` | 1,23 | 0,88 | 2,59 | 6,64 | 14.589 |
| Frio | `GET /api/di/lifetimes` | 0,84 | 0,60 | 1,82 | 3,18 | 14.589 |
| Quente | `GET /api/products/{id}` | 1,05 | 0,87 | 1,75 | 3,76 | 17.132 |
| Quente | `GET /api/products/{id}/price` | 1,05 | 0,87 | 1,76 | 3,34 | 17.132 |
| Quente | `GET /api/di/lifetimes` | 0,73 | 0,60 | 1,36 | 2,28 | 17.132 |

**Número usado no [artigo da série](https://github.com/LeaoSomogyi/lkd-java-vs-net-posts/tree/main/posts/02-injecao-dependencia)** (carga inteira, os 3 endpoints juntos): mediana das rodadas 2 a 5 (a 1ª é warmup e foi descartada), com o banco zerado entre rodadas, medida em 07/12/2026.

| req/s | p50 | p95 | p99 | req/s (mín–máx) | p99 (mín–máx) |
|---|---|---|---|---|---|
| 45.546 | 0,78 ms | 2,01 ms | 5,08 ms | 44.975–46.038 | 4,23–5,54 ms |

> Nesta medição, a carga inteira fez 43.768 req/s na rodada fria e 51.397 req/s na quente. O número do artigo fica mais perto da rodada **fria**.

## 9. Estrutura de pastas

```text
lkd-injecao-dependencia-2-net/
├── Lkd.InjecaoDependencia.sln
├── Directory.Build.props          # TFM, nullable, implicit usings, metadados
├── Directory.Packages.props       # Central Package Management
├── Dockerfile                     # multi-stage: sdk:10.0 -> aspnet:10.0, usuário não-root
├── docker-compose.yml             # mongo + app (+ k6 no profile "perf"); BLACK_FRIDAY_ENABLED
├── perf/
│   ├── load.js                    # k6 (idêntico ao do repo Java)
│   └── results/                   # summary-<stack>.json (gerado)
├── scripts/
│   └── smoke.sh                   # smoke test do contrato (idêntico ao do repo Java)
├── src/
│   └── Lkd.InjecaoDependencia.Api/
│       ├── Program.cs             # validação do container + registros + pipeline
│       ├── Configuration/         # AddMongo, AddProductRepository (decorator), AddApplicationClock, RegistrationCatalog, OpenAPI
│       ├── Context/               # RequestContext + CorrelationIdMiddleware
│       ├── Controllers/           # Products (CRUD + price), Di (lifetimes/decorator/registrations), Health
│       ├── Domain/                # Product, ProductNotFoundException
│       ├── Dtos/                  # requests/responses
│       ├── Lifetimes/             # sondas + LifetimeService + AddLifetimeProbes
│       ├── Pricing/               # IPricingPolicy, políticas, PricingService, AddPricingPolicies (keyed + if)
│       ├── Repositories/          # IProductRepository, Mongo, CountingProductRepository, RepositoryMetrics
│       ├── Services/              # IProductService + ProductService
│       └── Web/                   # ApiKeyFilter, GlobalExceptionHandler, ProblemDetails
└── tests/
    └── Lkd.InjecaoDependencia.Tests/
        ├── Infrastructure/        # ApiFactory, BlackFridayOffFactory, fake em memória, relógio fixo
        ├── LifetimesTests.cs      # peças 1 e 2
        ├── PricingTests.cs        # peça 3
        ├── DecoratorTests.cs      # peça 4
        ├── RegistrationsTests.cs, ContainerValidationTests.cs   # peça 5
        ├── ConditionalRegistrationTests.cs, ClockTests.cs       # peça 6
        ├── MongoNotRequiredTests.cs, ProductsTests.cs, OpenApiTests.cs
        └── AssemblyInfo.cs        # testes em série (contadores estáticos)
```

## 10. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
