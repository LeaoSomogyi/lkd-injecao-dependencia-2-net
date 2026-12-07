namespace Lkd.InjecaoDependencia.Api.Lifetimes;

/// <summary>
/// Peça 1 — sonda registrada com <c>AddSingleton&lt;SingletonProbe&gt;()</c> (no Spring: <c>@Component</c>).
/// Cada instância ganha um <see cref="Id"/> novo; o contador estático conta quantas foram criadas.
/// </summary>
public sealed class SingletonProbe
{
    private static long s_created;

    public SingletonProbe()
    {
        Interlocked.Increment(ref s_created);
    }

    /// <summary>Instâncias criadas desde que o processo subiu.</summary>
    public static long Created => Interlocked.Read(ref s_created);

    /// <summary>8 primeiros caracteres hex (minúsculos) de um GUID novo, gerado na construção.</summary>
    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
}
