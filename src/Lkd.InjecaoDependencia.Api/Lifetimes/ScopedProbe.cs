namespace Lkd.InjecaoDependencia.Api.Lifetimes;

/// <summary>
/// Peça 1 — sonda registrada com <c>AddScoped&lt;ScopedProbe&gt;()</c> (no Spring: <c>@Component @RequestScope</c>).
/// Cada instância ganha um <see cref="Id"/> novo; o contador estático conta quantas foram criadas.
/// </summary>
public sealed class ScopedProbe
{
    private static long s_created;

    public ScopedProbe()
    {
        Interlocked.Increment(ref s_created);
    }

    /// <summary>Instâncias criadas desde que o processo subiu.</summary>
    public static long Created => Interlocked.Read(ref s_created);

    /// <summary>8 primeiros caracteres hex (minúsculos) de um GUID novo, gerado na construção.</summary>
    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
}
