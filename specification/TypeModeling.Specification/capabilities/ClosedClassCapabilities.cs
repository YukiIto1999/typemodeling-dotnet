using static TypeModeling.Specification.LanguageVersion;

namespace TypeModeling.Specification;

/// <summary>閉じた class(C# 15)の宣言と派生の能力</summary>
public static partial class ClosedClassCapabilities
{
    /// <summary>閉じた class の宣言</summary>
    public static readonly Capability Declaration = new("ClosedClass.Declaration")
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.Declaration,
        References =
        [
            ClosedHierarchies("closed-hierarchies"),
            ClosedHierarchies("detailed-design"),
            ClosedHierarchies("syntax"),
        ],
        Semantics =
            "閉じた class は暗黙に abstract で、sealed と static を併せ持たず、abstract を明示しない。閉じた class から派生した class は、閉じたと宣言しない限り閉じていない。閉じた record も同じ。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(AttributeForm, Diagnostics.ClosedClassNotAbstract)
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ModifierForm)),
        ],
        Migrations =
        [
            new(AttributeForm, ModifierForm, CodeFixes.MigrateClosedClass)
            {
                Exclusions =
                [
                    new(
                        "InvalidDeclaration",
                        "abstract で宣言しない [Closed] の class は前の形で error(TYPMOD003)になり compile できないので、移行で保つ意味が無い。code fix は error の宣言を書き換えない。"
                    ),
                ],
            },
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>閉じた class からの直接の派生を同じ assembly に限ること</summary>
    public static readonly Capability SameAssembly = new("ClosedClass.SameAssembly")
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.DeclarationConstraint,
        References = [ClosedHierarchies("same-assembly-restriction")],
        Semantics =
            "閉じた class から直接派生する class は、閉じた class と同じ assembly と module にだけ置ける。閉じていない派生からの派生は他の assembly でもよい。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(AttributeForm, Diagnostics.ClosedClassDerivedAcrossAssemblies)
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ModifierForm)),
        ],
        Migrations = [new(AttributeForm, ModifierForm, CodeFixes.MigrateClosedClass)],
        Verifications = [Verification.Corpus],
    };

    /// <summary>派生の型引数を閉じた基底型が参照すること</summary>
    public static readonly Capability TypeParameters = new("ClosedClass.TypeParameters")
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.DeclarationConstraint,
        References = [ClosedHierarchies("type-parameter-restriction")],
        Semantics =
            "閉じた class から直接派生する generic の class は、全ての型引数を基底型の指定に使う。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(AttributeForm, Diagnostics.ClosedClassUnreferencedTypeParameter)
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ModifierForm)),
        ],
        Migrations = [new(AttributeForm, ModifierForm, CodeFixes.MigrateClosedClass)],
        Verifications = [Verification.Corpus],
    };

    /// <summary>閉じた class の網羅に数える派生の集合</summary>
    public static readonly Capability SubtypeSet = new("ClosedClass.SubtypeSet")
    {
        Group = Group.ClosedClass,
        Aspect = Aspect.ExhaustivenessAndReachability,
        References =
        [
            ClosedHierarchies("exhaustiveness-in-switches"),
            ClosedHierarchies("exhaustiveness-when-a-subtype-cant-be-used"),
            ClosedHierarchies("subtype-constraints-do-not-affect-exhaustiveness"),
            ClosedHierarchies("exhaustiveness-when-no-subtypes-exist"),
            ClosedHierarchies("exhaustiveness-of-type-parameters-constrained-to-closed-type"),
            ClosedHierarchies("determining-subtypes-of-a-closed-class"),
        ],
        Semantics =
            "閉じた class の照合は、基底型の構築を持つ派生の宣言の集合を網羅すれば網羅である。使う場所で使えない派生(制約、アクセス)があれば派生では網羅できず、型引数の制約は集合を絞らず、派生の無い閉じた class の空の照合は網羅でない。閉じた class に制約した型引数の照合も同じ集合で判定する。",
        Bands =
        [
            Spans.Between(
                CSharp73,
                CSharp14,
                Library(
                    AttributeForm,
                    Diagnostics.ClosedSwitchNotExhaustive,
                    Diagnostics.ExhaustiveStatementMissesCase,
                    Diagnostics.UnreachableArm
                )
            ),
            Spans.Between(CSharp15, CSharp15, new Provision.ByLanguage(ModifierForm)),
        ],
        Migrations = [new(AttributeForm, ModifierForm, CodeFixes.MigrateClosedClass)],
        Verifications = [Verification.Corpus],
    };

    private static Form AttributeForm =>
        new(
            "ClosedAttribute",
            "[Closed] public abstract class Shape { } public sealed class Circle : Shape { }(9 から [Closed] public abstract record Shape。C# 15 でも閉じた扱いを保つ)",
            CSharp73
        );

    private static Form ModifierForm =>
        new(
            "ClosedModifier",
            "public closed class Shape { } public sealed class Circle : Shape { }(closed record も同じ)",
            CSharp15
        );

    private static Provision.ByLibrary Library(Form form, params DiagnosticSpec[] enforcedBy) =>
        new(form) { EnforcedBy = enforcedBy };

    private static SectionRef ClosedHierarchies(string anchor) =>
        new(CSharpSources.ClosedHierarchies, anchor);
}
