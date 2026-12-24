using static TypeModeling.Specification.ExclusionKind;

namespace TypeModeling.Specification;

public static partial class RustOperatorExclusions
{
    /// <summary>as による型の変換</summary>
    public static readonly IReadOnlyList<Exclusion> Casts =
    [
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の cast の式 (T)e が値を指定の型へ明示に変換する(C# 1.0)。",
            "r-expr.as",
            "r-expr.as.syntax",
            "r-expr.as.intro",
            "r-expr.as.result"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            GivenByCSharp,
            "C# の enum から整数への明示の変換 (int)color が member の値を返す(C# 1.0)。閉じた enum への変換の制限は ClosedEnum.Conversion が扱う。",
            "r-expr.as.enum",
            "r-expr.as.enum.discriminant"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "Drop を実装する enum の変換の禁止。C# の enum は Dispose と finalizer を持てず、C# の変換の規則に従う。",
            "r-expr.as.enum.no-drop"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "数値、文字、bool の変換の規則と、as で書ける変換の表。C# は自身の明示の数値変換と char の変換の規則に従う(checked と unchecked の文脈、bool は整数へ変換しない)。",
            "r-expr.as.coercions",
            "r-expr.as.numeric",
            "r-expr.as.numeric.int-same-size",
            "r-expr.as.numeric.int-truncation",
            "r-expr.as.numeric.int-extension",
            "r-expr.as.numeric.float-as-int",
            "r-expr.as.numeric.int-as-float",
            "r-expr.as.numeric.float-widening",
            "r-expr.as.numeric.float-narrowing",
            "r-expr.as.bool-char-as-int",
            "r-expr.as.u8-as-char"
        ),
        .. Excluding.Sections(
            RustSources.OperatorExpressions,
            NotTypeModeling,
            "pointer と address の変換。C# は unsafe の文脈の pointer の変換の規則に従う。",
            "r-expr.as.pointer-as-int",
            "r-expr.as.int-as-pointer",
            "r-expr.as.pointer",
            "r-expr.as.pointer.behavior",
            "r-expr.as.pointer.sized",
            "r-expr.as.pointer.discard-metadata",
            "r-expr.as.pointer.unsized.unchanged",
            "r-expr.as.pointer.unsized.slice",
            "r-expr.as.pointer.unsized.trait",
            "r-expr.as.pointer.unsized.compound"
        ),
    ];
}
