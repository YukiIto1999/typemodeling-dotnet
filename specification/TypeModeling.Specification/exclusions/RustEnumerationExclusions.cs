using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

/// <summary>Rust の列挙型で、どの能力にも写さない節</summary>
public static class RustEnumerationExclusions
{
    /// <summary>判別の値</summary>
    public static readonly IReadOnlyList<Exclusion> Discriminants =
    [
        .. Excluding.Sections(
            RustSources.Enumerations,
            GivenByCSharp,
            "C# の enum の member は基底の整数の型(既定は int)の値を持ち、= と定数の式で明示し、省けば前の member の値に 1 を足し、最初の member は 0 になる(C# 1.0)。union の case は整数の値でなく型で区別する。",
            "r-items.enum.discriminant",
            "r-items.enum.discriminant.intro",
            "r-items.enum.discriminant.type",
            "r-items.enum.discriminant.explicit",
            "r-items.enum.discriminant.explicit.intro",
            "r-items.enum.discriminant.explicit.unit-only",
            "r-items.enum.discriminant.implicit"
        ),
        .. Excluding.Sections(
            RustSources.Enumerations,
            GivenByCSharp,
            "C# は省いた値が基底の型の範囲を超える enum の member を error にする(CS0543、C# 1.0)。",
            "r-items.enum.discriminant.restrictions",
            "r-items.enum.discriminant.restrictions.above-max-discriminant"
        ),
        .. Excluding.Sections(
            RustSources.Enumerations,
            GivenByCSharp,
            "C# の enum は型引数を持てず、member の値は定数の式に限る(C# 1.0)。",
            "r-items.enum.discriminant.restrictions.generics"
        ),
        .. Excluding.Sections(
            RustSources.Enumerations,
            GivenByCSharp,
            "C# の enum は明示の変換で基底の整数の値を取り出す((int)Color.Red、C# 1.0)。閉じた enum への変換の制限は ClosedEnum.Conversion が扱う。union の case は整数へ変換しない。",
            "r-items.enum.discriminant.coercion",
            "r-items.enum.discriminant.coercion.intro",
            "r-items.enum.discriminant.coercion.fieldless"
        ),
        .. Excluding.Sections(
            RustSources.Enumerations,
            NotTypeModeling,
            "repr による値の表現の指定と、unsafe の pointer による読み出しは型のモデル化でない。C# の enum の基底の型は enum E : byte で選び、union の case は整数の値を持たない(C# の規則に従う)。",
            "r-items.enum.discriminant.type-primitive",
            "r-items.enum.discriminant.explicit.primitive-repr",
            "r-items.enum.discriminant.access-memory"
        ),
        .. Excluding.Sections(
            RustSources.Enumerations,
            Declined,
            "case の判別を値として取り出す API は与えない。union の case は型で区別するので、同じ case かは a.Value?.GetType() == b.Value?.GetType() で比べる。",
            "r-items.enum.discriminant.access-opaque"
        ),
        .. Excluding.Sections(
            RustSources.Enumerations,
            Declined,
            "同じ値の member を禁じない。C# の enum は値で区別し、同じ値の member は別名になる。網羅は値で数えるので別名は case を増やさない。改名の互換に別名を使う C# の書き方を残すため禁じない。",
            "r-items.enum.discriminant.restrictions.same-discriminant"
        ),
    ];

    /// <summary>variant の可視性</summary>
    public static readonly IReadOnlyList<Exclusion> Visibility =
    [
        .. Excluding.Sections(
            RustSources.Enumerations,
            GivenByCSharp,
            "C# の enum の member は accessibility の修飾子を書けず(構文の error)、enum と同じに見える(C# 1.0)。union の case は型なので、その accessibility は C# の型の規則に従う。",
            "r-items.enum.variant-visibility"
        ),
    ];
}
