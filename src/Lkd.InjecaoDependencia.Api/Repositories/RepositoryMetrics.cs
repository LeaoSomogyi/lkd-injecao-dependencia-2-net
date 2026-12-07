namespace Lkd.InjecaoDependencia.Api.Repositories;

/// <summary>Operações do repository (os nomes no JSON são os mesmos do repo Java).</summary>
public enum RepositoryOperation
{
    FindAll,
    FindById,
    Insert,
    Update,
    DeleteById,
}

/// <summary>Contadores atuais, na forma do <c>calls</c> do <c>/api/di/decorator</c>.</summary>
public sealed record RepositoryCalls(long FindAll, long FindById, long Insert, long Update, long DeleteById);

/// <summary>
/// Peça 4 — um contador por operação do repository. <b>Singleton</b> (nos dois lados): o decorator
/// é scoped (nasce a cada requisição), mas os números precisam sobreviver entre requisições.
/// </summary>
/// <remarks>Scoped consumindo singleton é sempre seguro; o contrário é que é a dependência cativa.</remarks>
public sealed class RepositoryMetrics
{
    private readonly long[] _counters = new long[Enum.GetValues<RepositoryOperation>().Length];

    public void Increment(RepositoryOperation operation) =>
        Interlocked.Increment(ref _counters[(int)operation]);

    public RepositoryCalls Snapshot() => new(
        Read(RepositoryOperation.FindAll),
        Read(RepositoryOperation.FindById),
        Read(RepositoryOperation.Insert),
        Read(RepositoryOperation.Update),
        Read(RepositoryOperation.DeleteById));

    private long Read(RepositoryOperation operation) => Interlocked.Read(ref _counters[(int)operation]);
}
