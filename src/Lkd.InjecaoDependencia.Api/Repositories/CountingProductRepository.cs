using Lkd.InjecaoDependencia.Api.Domain;

namespace Lkd.InjecaoDependencia.Api.Repositories;

/// <summary>
/// Peça 4 — <b>decorator</b>: implementa <see cref="IProductRepository"/>, conta cada operação em
/// <see cref="RepositoryMetrics"/> e delega para o repository "de verdade" (<see cref="Inner"/>).
/// </summary>
/// <remarks>
/// Não sabe nada de DI: recebe o "miolo" pelo construtor. Quem monta a cadeia é a factory em
/// <c>Configuration/RepositoryServiceCollectionExtensions.cs</c>. No Spring, a mesma classe é montada
/// por um <c>@Bean @Primary</c> que recebe <c>@Qualifier("mongoProductRepository") ProductRepository</c>.
/// </remarks>
public sealed class CountingProductRepository(IProductRepository inner, RepositoryMetrics metrics) : IProductRepository
{
    /// <summary>O repository decorado (exposto para o <c>/api/di/decorator</c> montar a cadeia).</summary>
    public IProductRepository Inner => inner;

    public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        metrics.Increment(RepositoryOperation.FindAll);
        return inner.GetAllAsync(cancellationToken);
    }

    public Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        metrics.Increment(RepositoryOperation.FindById);
        return inner.GetByIdAsync(id, cancellationToken);
    }

    public Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        metrics.Increment(RepositoryOperation.Insert);
        return inner.AddAsync(product, cancellationToken);
    }

    public Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        metrics.Increment(RepositoryOperation.Update);
        return inner.UpdateAsync(product, cancellationToken);
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        metrics.Increment(RepositoryOperation.DeleteById);
        return inner.DeleteAsync(id, cancellationToken);
    }
}
