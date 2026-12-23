using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>union を認識する型の能力</summary>
public static partial class UnionCapabilities
{
    /// <summary>union を認識する属性と interface の型</summary>
    public static readonly Capability Polyfill = new("Union.Polyfill")
    {
        Group = Group.Union,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Unions("union-interfaces"),
            Unions("union-access-interface"),
            Unions("namespace-of-iunion-interface"),
            Unions("resolved-what-if-types-for-union-declaration-are-missing"),
            Unions("resolved-design-of-generic-iunion-interface"),
        ],
        Semantics =
            "union の型は System.Runtime.CompilerServices の UnionAttribute を持って IUnion を実装し、コンパイラは名前でこれらを認識し、実行時は IUnion.Value で中身を読める。",
        Bands =
        [
            new(CSharp73, CSharp15, Library(PolyfillForm))
            {
                Runtimes = [Runtime.NetStandard20, Runtime.Net10],
            },
            new(CSharp73, CSharp15, new Provision.ByLanguage(PolyfillForm))
            {
                Runtimes = [Runtime.Net11],
            },
        ],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    private static Form PolyfillForm =>
        new(
            "RecognizedByName",
            "[Union] か union の宣言だけを書き、UnionAttribute と IUnion を書かない(netstandard2.0 と net10.0 は assembly ごとに internal と Embedded の型を生成し、net11.0 は BCL の型を使う)",
            CSharp73
        );
}
