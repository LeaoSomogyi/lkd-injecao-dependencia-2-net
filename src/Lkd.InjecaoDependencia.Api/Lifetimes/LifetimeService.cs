namespace Lkd.InjecaoDependencia.Api.Lifetimes;

/// <summary>
/// Peça 1 — um service que recebe as três sondas pelo construtor, para comparar com as do controller.
/// </summary>
/// <remarks>
/// <b>Lifetime: scoped</b> (convenção da série para services no .NET). No Spring, o mesmo
/// <c>LifetimeService</c> é <b>singleton</b> (o padrão, sem anotação) — e é por isso que lá o
/// <c>transient</c> injetado nele vira dependência cativa. Aqui, como o service nasce a cada requisição,
/// o transient também.
/// <para>
/// E se este service fosse singleton aqui? Com <c>ValidateScopes</c>/<c>ValidateOnBuild</c> ligados, a
/// aplicação NEM SUBIRIA: singleton recebendo <see cref="ScopedProbe"/> (scoped) é recusado no
/// <c>Build()</c>. Já o <see cref="TransientProbe"/> dentro de um singleton o .NET aceita em silêncio
/// (é a mesma "cativa" do Spring) — a validação só olha scoped.
/// </para>
/// </remarks>
public sealed class LifetimeService(SingletonProbe singleton, ScopedProbe scoped, TransientProbe transient)
{
    public SingletonProbe Singleton => singleton;

    public ScopedProbe Scoped => scoped;

    public TransientProbe Transient => transient;
}
