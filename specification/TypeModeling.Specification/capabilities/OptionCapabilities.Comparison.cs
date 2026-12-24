namespace TypeModeling.Specification;

public static partial class OptionCapabilities
{
    /// <summary>構造の等価</summary>
    public static readonly Capability Equality = new("Option.Equality")
    {
        Group = Group.Option,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Rust("impl-PartialEq-for-Option%3CT%3E"),
            Rust("impl-Eq-for-Option%3CT%3E"),
            Rust("impl-StructuralPartialEq-for-Option%3CT%3E"),
            Rust("impl-Hash-for-Option%3CT%3E"),
            ValueOptions("definition"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "二つの Option はともに None のとき、またはともに Some で値が等しいときに等しい。等しい Option は同じハッシュ値を持ち、== と != は Equals と一致する。",
        Bands = Library(
            "StructuralEquality",
            "public bool Equals(Option<T> other); public override int GetHashCode(); "
                + "public static bool operator ==(Option<T> left, Option<T> right); public static bool operator !=(Option<T> left, Option<T> right); "
                + "bool same = found == Option.Some(42);"
        ),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>case と値による全順序</summary>
    public static readonly Capability Ordering = new("Option.Ordering")
    {
        Group = Group.Option,
        Aspect = Aspect.RuntimeBehavior,
        References =
        [
            Rust("impl-PartialOrd-for-Option%3CT%3E"),
            Rust("impl-Ord-for-Option%3CT%3E"),
            ValueOptions("definition"),
            Comparisons.Behavior,
            Comparisons.Trait,
        ],
        Semantics =
            "Option は None を Some より前に置き、Some どうしは値の順序で比べる。順序は値の型が比較できるときだけ定まり、<、<=、>、>= は CompareTo と一致する。",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                new Form(
                    "ComparableOption",
                    "public int CompareTo(Option<T> other); public static bool operator <(Option<T> left, Option<T> right); "
                        + "<=、>、>= と IComparable も持ち、値は Comparer<T>.Default で比べる。var sorted = deadlines.OrderBy(deadline => deadline);",
                    LanguageVersion.CSharp73
                ),
                "型引数に依らず IComparable と比較の演算子を持ち、比較できない型引数の Option を比べると実行時に ArgumentException を投げる。直接の比較と、比較を求める型引数や並べ替えの鍵への使用は TYPMOD050 が build の時に報告する。",
                "C# は型引数が比較できるときだけ interface を実装する条件付きの実装を書けない。"
            )
            {
                EnforcedBy = [Diagnostics.IncomparableResultOrOptionOrdering],
            }
        ),
        Verifications = [Verification.RuntimeLaws, Verification.Corpus],
    };
}
