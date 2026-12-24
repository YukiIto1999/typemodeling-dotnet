using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>閉じた enum(C# 16 の提案)の能力</summary>
public static class ClosedEnumCapabilities
{
    /// <summary>閉じた enum の宣言</summary>
    public static readonly Capability Declaration = new("ClosedEnum.Declaration")
    {
        Group = Group.ClosedEnum,
        Aspect = Aspect.Declaration,
        References =
        [
            ClosedEnums("closed-enums"),
            ClosedEnums("detailed-design"),
            ClosedEnums("syntax"),
            ClosedEnums("enforcement"),
            ClosedEnums("lowering"),
            new(RustSources.Enumerations, "r-items.enum.fieldless"),
            new(RustSources.Enumerations, "r-items.enum.unit-only"),
        ],
        Semantics =
            "閉じた enum は名前付きの member だけを値に持つ enum で、整数の 0 に当たる member を宣言し、metadata に閉じた印を持つ。",
        Bands = Spans.Everywhere(Library(AttributeForm, Diagnostics.ClosedEnumWithoutZero)),
        Planned = Planned,
        Verifications = [Verification.Corpus],
    };

    /// <summary>閉じた enum への明示の変換の制限</summary>
    public static readonly Capability Conversion = new("ClosedEnum.Conversion")
    {
        Group = Group.ClosedEnum,
        Aspect = Aspect.ConstructionAndConversion,
        References = [ClosedEnums("enforcement")],
        Semantics =
            "閉じた enum への明示の enum 変換は、宣言した member に当たる値の定数からだけ許す。0 の暗黙の変換は 0 の member に当たる。",
        Bands = Spans.Everywhere(Library(AttributeForm, Diagnostics.ClosedEnumConversion)),
        Planned = Planned,
        Verifications = [Verification.Corpus],
    };

    /// <summary>閉じた enum を返す演算の制限</summary>
    public static readonly Capability Arithmetic = new("ClosedEnum.Arithmetic")
    {
        Group = Group.ClosedEnum,
        Aspect = Aspect.ConstructionAndConversion,
        References = [ClosedEnums("enforcement")],
        Semantics =
            "閉じた enum を返す演算子は定数の operand にだけ使え、宣言した member に当たらない値を作れば error である。閉じた enum を返さない演算子(==、比較)は制限しない。",
        Bands = Spans.Everywhere(Library(AttributeForm, Diagnostics.ClosedEnumArithmetic)),
        Planned = Planned,
        Verifications = [Verification.Corpus],
    };

    /// <summary>閉じた enum の網羅</summary>
    public static readonly Capability Exhaustiveness = new("ClosedEnum.Exhaustiveness")
    {
        Group = Group.ClosedEnum,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References =
        [
            ClosedEnums("exhaustiveness-in-switches"),
            new SectionRef(RustSources.Patterns, "r-patterns.const.translation"),
        ],
        Semantics =
            "閉じた enum の全ての member を扱う switch は網羅で、その後の閉じた enum の型の arm は到達できない。member は値で数え、member の名前、同じ値の const、cast した定数のどれで書いた pattern も同じ member に当たる。",
        Bands = Spans.Everywhere(
            Library(
                AttributeForm,
                Diagnostics.ClosedEnumUnnamedValue,
                Diagnostics.ExhaustiveStatementMissesCase,
                Diagnostics.UnreachableArm
            )
        ),
        Planned = Planned,
        Verifications = [Verification.Corpus],
    };

    private static Form AttributeForm =>
        new("ClosedEnumAttribute", "[Closed] public enum Color { Red, Green, Blue }", CSharp73);

    private static PlannedForm Planned =>
        new(
            new("ClosedEnumModifier", "public closed enum Color { Red, Green, Blue }", CSharp16),
            CSharp16,
            "提案の段階。Roslyn 5.12 は LangVersion preview でも closed enum を CS0106 にする。提案の意味が変わっても、[Closed] の形は各能力の意味(提案の closed-enums の版の意味)を保ち、診断の発火条件を変えない。closed enum を実装した compiler が出たら、C# 16 を対応の範囲に入れる前に、能力の意味、TYPMOD018〜020 の診断、[Closed] の形から closed enum への移行の code fix を実装の意味と照らして見直し、意味が違う所は移行の注意として CHANGELOG に書く"
        );

    private static Provision.ByLibrary Library(Form form, params DiagnosticSpec[] enforcedBy) =>
        new(form) { EnforcedBy = enforcedBy };

    private static SectionRef ClosedEnums(string anchor) => new(CSharpSources.ClosedEnums, anchor);
}
