using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>閉じた class の変換・metadata・他の言語からの派生の能力</summary>
public static partial class ClosedClassCapabilities
{
    /// <summary>閉じた階層が実装しない interface への変換の禁止</summary>
    public static readonly Capability InterfaceConvertibility = new(
        "ClosedClass.InterfaceConvertibility"
    )
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.ConstructionAndConversion,
        References = [ClosedHierarchies("interface-convertibility-of-closed-classes")],
        Semantics =
            "派生が全て sealed か閉じた階層を持つ閉じた class は、階層のどの型も実装しない interface へ明示に変換できない(sealed の class から実装しない interface への変換と同じ)。",
        Bands = Spans.Everywhere(
            Library(AttributeOrModifierForm, Diagnostics.ClosedClassInterfaceConversion)
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>閉じた class を認識する metadata の属性</summary>
    public static readonly Capability Polyfill = new("ClosedClass.Polyfill")
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.RuntimeBehavior,
        References = [ClosedHierarchies("lowering")],
        Semantics =
            "閉じた class は metadata に閉じた印(IsClosedTypeAttribute)を持ち、参照する assembly の compiler と analyzer はその印で閉じた class を認識する。BCL に属性の無い実行時(netstandard2.0、net10.0)は、IsClosedTypeAttribute と、netstandard2.0 では CompilerFeatureRequiredAttribute を internal で生成する。",
        Bands =
        [
            Spans.Between(CSharp73, CSharp14, Library(AttributeForm)),
            new(CSharp15, CSharp15, Library(ModifierForm))
            {
                Runtimes = [Runtime.NetStandard20, Runtime.Net10],
            },
            new(CSharp15, CSharp15, new Provision.ByLanguage(ModifierForm))
            {
                Runtimes = [Runtime.Net11],
            },
        ],
        Migrations = [new(AttributeForm, ModifierForm, CodeFixes.MigrateClosedClass)],
        Verifications = [Verification.Corpus, Verification.BuildIntegration],
    };

    /// <summary>閉じた class を知らない言語と compiler からの派生の阻止</summary>
    public static readonly Capability ForeignDerivation = new("ClosedClass.ForeignDerivation")
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.DeclarationConstraint,
        References =
        [
            ClosedHierarchies("blocking-subtyping-from-other-languagescompilers"),
            ClosedHierarchies("multiple-compilerfeaturerequiredattributes"),
        ],
        Semantics =
            "閉じた class の全てのコンストラクタは CompilerFeatureRequired(\"ClosedClasses\") を持ち、閉じた class を知らない言語と compiler は派生できない。他の必須の機能も同じコンストラクタに別の CompilerFeatureRequired で並ぶ。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                new Provision.ByAlternative(
                    AttributeForm,
                    "TypeModeling の analyzer を通らない言語(VB、F#)の派生を compile の時に防げない。C# の派生は analyzer が別の assembly からの派生を禁じて防ぎ、analyzer を通らない派生は Testing.ClosedHierarchyAcrossAssemblies がテストの時に閉包の全ての型から見つける。",
                    "CompilerFeatureRequired は compiler が予約した属性で、C# の source に書くと CS8335 になる(generator の出力も source なので同じ)。7.3〜14 の [Closed] の形は compiler が閉じないので、他の言語を止める印を metadata に置けない。"
                )
                {
                    EnforcedBy = [Diagnostics.ClosedClassDerivedAcrossAssemblies],
                }
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ModifierForm)),
        ],
        Migrations = [new(AttributeForm, ModifierForm, CodeFixes.MigrateClosedClass)],
        Verifications = [Verification.Corpus],
    };

    private static Form AttributeOrModifierForm =>
        new(
            "ClosedHierarchyConversion",
            "(IComparable)shape(Shape の階層が全て sealed か閉じていて、どれも IComparable を実装しないとき error)",
            CSharp73
        );
}
