namespace Lkd.InjecaoDependencia.Api.Lifetimes;

/// <summary>
/// Peça 1 — sonda registrada com <c>AddTransient&lt;TransientProbe&gt;()</c> (no Spring: <c>@Component @Scope("prototype")</c>).
/// Cada instância ganha um <see cref="Id"/> novo; o contador estático conta quantas foram criadas.
/// </summary>
public sealed class TransientProbe
{
    private static long s_created;

    public TransientProbe()
    {
        Interlocked.Increment(ref s_created);
    }

    /// <summary>Instâncias criadas desde que o processo subiu.</summary>
    public static long Created => Interlocked.Read(ref s_created);

    /// <summary>8 primeiros caracteres hex (minúsculos) de um GUID novo, gerado na construção.</summary>
    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
}
