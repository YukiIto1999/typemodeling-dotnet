namespace TypeModeling.Specification;

/// <summary>代数的データ型の値の複製と更新・再帰する宣言の能力</summary>
public static partial class DataTypeShapeCapabilities
{
    /// <summary>一部の member だけを変えた複製</summary>
    public static readonly Capability CopyAndUpdate = new("DataTypeShape.CopyAndUpdate")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            new SectionRef(FSharpSources.Records, "records-f"),
            new SectionRef(FSharpSources.Records, "syntax"),
            new SectionRef(FSharpSources.Records, "creating-records-by-using-record-expressions"),
            new SectionRef(FSharpSources.Records, "compose-records-with-spreads"),
        ],
        Semantics =
            "不変の値から、名前を挙げた member だけを変え、他の member を写した新しい値を作る",
        Bands =
        [
            Spans.Between(
                LanguageVersion.CSharp73,
                LanguageVersion.CSharp8,
                new Provision.ByAlternative(
                    WithMethodForm,
                    "member ごとの With の method を連ねて書く。別の型の値の member を並べ写す spread は無い",
                    "7.3 から 8 に with 式と record が無い"
                )
            ),
            Spans.Between(
                LanguageVersion.CSharp9,
                LanguageVersion.CSharp15,
                new Provision.ByAlternative(
                    WithExpressionForm,
                    "別の型の値の member を並べ写す spread は無く、構築の引数に一つずつ書く",
                    "C# の with 式は同じ型の複製だけを作る"
                )
            ),
        ],
        Migrations =
        [
            new Migration(WithMethodForm, WithExpressionForm, CodeFixes.MigrateEquatableClass)
            {
                Exclusions = [RecordChangesMeaning],
            },
        ],
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>自分と互いを参照する型</summary>
    public static readonly Capability RecursiveTypes = new("DataTypeShape.RecursiveTypes")
    {
        Group = Group.DataTypeShape,
        Aspect = Aspect.Declaration,
        References = [new SectionRef(FSharpSources.Records, "creating-mutually-recursive-records")],
        Semantics = "型の member は、宣言の順に依らず、自分の型と互いの型を持てる",
        Bands = Spans.Everywhere(new Provision.ByLanguage(RecursiveForm)),
        Verifications = [Verification.Corpus],
    };

    private static Form WithMethodForm =>
        new(
            "WithMethods",
            "circle.WithRadius(2)。generator が [Equatable] の class の get だけの property ごとに With の method を作る",
            LanguageVersion.CSharp73
        );

    private static Form WithExpressionForm =>
        new("WithExpression", "circle with { Radius = 2 }", LanguageVersion.CSharp9);

    private static Form RecursiveForm =>
        new(
            "RecursiveMembers",
            "public sealed record Person(string Name, Address Address); public sealed record Address(string City, Person Owner); 宣言の順と and の連結は要らない",
            LanguageVersion.CSharp73
        );
}
