namespace TypeModeling.Specification;

public static partial class ResultCapabilities
{
    /// <summary>構造の等価</summary>
    public static readonly Capability Equality = new("Result.Equality")
    {
        Group = Group.Result,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Rust("impl-PartialEq-for-Result%3CT,+E%3E"),
            Rust("impl-Eq-for-Result%3CT,+E%3E"),
            Rust("impl-StructuralPartialEq-for-Result%3CT,+E%3E"),
            Rust("impl-Hash-for-Result%3CT,+E%3E"),
            Doc("remarks"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "二つの Result は同じ case を持ち、その値が等しいときに等しい。等しい Result は同じハッシュ値を持ち、== と != は Equals と一致する。",
        Bands = Library(
            "StructuralEquality",
            "public bool Equals(Result<TValue, TFailure> other); public override int GetHashCode(); "
                + "public static bool operator ==(Result<TValue, TFailure> left, Result<TValue, TFailure> right); public static bool operator !=(Result<TValue, TFailure> left, Result<TValue, TFailure> right); "
                + "bool same = parsed == Result.Succeeded(42);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>case と値による全順序</summary>
    public static readonly Capability Ordering = new("Result.Ordering")
    {
        Group = Group.Result,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Rust("impl-PartialOrd-for-Result%3CT,+E%3E"),
            Rust("impl-Ord-for-Result%3CT,+E%3E"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "Result は Succeeded を Failed より前に置き、同じ case どうしはその値の順序で比べる。順序は成功と失敗の型がともに比較できるときだけ定まり、<、<=、>、>= は CompareTo と一致する。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                new Form(
                    "ComparableResult",
                    "public int CompareTo(Result<TValue, TFailure> other); public static bool operator <(Result<TValue, TFailure> left, Result<TValue, TFailure> right); "
                        + "<=、>、>= と IComparable も持ち、値は Comparer<TValue>.Default と Comparer<TFailure>.Default で比べる。var sorted = results.OrderBy(result => result);",
                    LanguageVersion.CSharp73
                ),
                "型引数に依らず IComparable と比較の演算子を持ち、比較できない型引数の Result を比べると実行時に ArgumentException を投げる。直接の比較と、比較を求める型引数や並べ替えの鍵への使用は TYPMOD050 が build の時に報告する。",
                "C# は型引数が比較できるときだけ interface を実装する条件付きの実装を書けない。"
            )
            {
                EnforcedBy = [Diagnostics.IncomparableResultOrOptionOrdering],
            }
        ),
        Verifications = [Verification.RuntimeLaws, Verification.Corpus],
    };
}
