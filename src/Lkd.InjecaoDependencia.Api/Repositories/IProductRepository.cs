using Lkd.InjecaoDependencia.Api.Domain;

namespace Lkd.InjecaoDependencia.Api.Repositories;

/// <summary>
/// Abstração de persistência — uma interface DO DOMÍNIO (os mesmos 5 métodos do <c>ProductRepository</c>
/// do repo Java). Quem a injeta recebe o decorator <see cref="CountingProductRepository"/>, que delega
/// para o <see cref="MongoProductRepository"/> (nos testes, para um fake em memória).
/// </summary>
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Retorna <c>null</c> se não existir OU se o id não for um ObjectId válido.</summary>
    Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary>Substitui o documento inteiro. <c>false</c> se não encontrou.</summary>
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary><c>false</c> se não encontrou.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
