namespace TypeModeling.Specification;

/// <summary>検証付きの値オブジェクトの宣言と構築の能力</summary>
public static partial class ValueObjectCapabilities
{
    /// <summary>値オブジェクトの宣言</summary>
    public static readonly Capability Declaration = new("ValueObject.Declaration")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.Declaration,
        LibraryRationale =
            "F# の private な一つの case の判別共用体と Rust の private な field の tuple struct に当たる newtype を、C# の宣言一つで書く。検証を経た値だけが型を持つ(parse, don't validate)",
        Semantics =
            "値オブジェクトは一つの基底値を包み、宣言の Parse の検証を通った値だけがその型の値になる",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ClassForm)
            {
                EnforcedBy = [Diagnostics.ValueObjectParseSignature],
            }
        ),
        RetiredForms =
        [
            new RetiredForm(
                new Migration(RecordForm, ClassForm, CodeFixes.MigrateValueObjectRecordForm),
                Diagnostics.ValueObjectRecordFormRetired,
                "0.6.0"
            ),
        ],
        Verifications = [Verification.Corpus],
    };

    /// <summary>Parse の署名</summary>
    public static readonly Capability ParseSignature = new("ValueObject.ParseSignature")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.DeclarationConstraint,
        LibraryRationale =
            "検証の入口を一つの署名に決め、generator の構築と直列化の読み込みがその入口だけを通る",
        Semantics =
            "値オブジェクトは基底値を一つか field を二つ以上、値で取り、自身の型か失敗を Result で返す public static の Parse をちょうど一つ持つ",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ParseForm)
            {
                EnforcedBy = [Diagnostics.ValueObjectParseSignature],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>複数 field の値オブジェクト</summary>
    public static readonly Capability MultiField = new("ValueObject.MultiField")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.Declaration,
        LibraryRationale =
            "F# の private な record と Rust の private な field の struct に当たる、複数の値の組み合わせを検証する型を、C# の宣言一つで書く。範囲の下限と上限のような field の間の不変を Parse が守る",
        Semantics =
            "複数 field の値オブジェクトは Parse の引数の列を field に持ち、Parse の検証を通った組み合わせだけがその型の値になる。field ごとの読み出し、分解、構造の等価を持つ",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(MultiFieldForm)
            {
                EnforcedBy =
                [
                    Diagnostics.ValueObjectParseSignature,
                    Diagnostics.ValueObjectFieldName,
                ],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>検証を経ない経路を持たない宣言の形</summary>
    public static readonly Capability Shape = new("ValueObject.Shape")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.DeclarationConstraint,
        References =
        [
            new SectionRef(FSharpSources.Records, "creating-records-by-using-record-expressions"),
            new SectionRef(FSharpSources.Records, "records-and-members"),
        ],
        Semantics =
            "値の表現を隠した型は、外から複製と更新、書き込み、別の構築の経路で値を作らせない",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ShapeForm) { EnforcedBy = [Diagnostics.ValueObjectShape] }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>宣言の外での構築の禁止</summary>
    public static readonly Capability Construction = new("ValueObject.Construction")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.ConstructionAndConversion,
        References =
        [
            new SectionRef(FSharpSources.Records, "accessibility-modifiers-on-records"),
            new SectionRef(FSharpSources.Records, "record-constructors"),
        ],
        Semantics = "表現を private にした型の値は、型を宣言した所の外で直接に構築できない",
        Bands = Spans.Everywhere(
            new Provision.ByLibrary(ConstructionForm)
            {
                EnforcedBy = [Diagnostics.ValueObjectConstructedOutside],
            }
        ),
        Verifications = [Verification.Corpus],
    };

    /// <summary>struct の値オブジェクト</summary>
    public static readonly Capability Struct = new("ValueObject.Struct")
    {
        Group = Group.ValueObject,
        Aspect = Aspect.Declaration,
        References =
        [
            new SectionRef(FSharpSources.Records, "remarks"),
            new SectionRef(FSharpSources.DiscriminatedUnions, "struct-discriminated-unions"),
        ],
        Semantics = "値型の値オブジェクトも、Parse の検証を通った値だけがその型の値になる",
        Bands = Spans.Everywhere(
            new Provision.ByAlternative(
                StructForm,
                "default(T) と引数なしの構築は 032 が禁じるが、配列の要素と field の初期値の default は検出できず、その Value の読み出しが InvalidOperationException を投げる",
                "C# の struct は全ての型に検証を経ない default の値があり、言語はそれを禁じられない"
            )
            {
                EnforcedBy = [Diagnostics.ValueObjectStructDefault],
            }
        ),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    private static Form ClassForm =>
        new(
            "ValueObjectClass",
            "[ValueObject] public sealed partial class Email { public static Result<Email, EmailError> Parse(string value) => … new Email(value) … }。generator が private コンストラクタと Value を作る",
            LanguageVersion.CSharp73
        );

    private static Form RecordForm =>
        new(
            "ValueObjectRecord",
            "[ValueObject<string>] public sealed partial record Email { private static Result<string, EmailError> Parse(string value) … }。generator が Result<Email, EmailError> を返す Create を作る",
            LanguageVersion.CSharp11
        );

    private static Form ParseForm =>
        new(
            "Parse",
            "public static Result<Email, EmailError> Parse(string value)。基底値の型は Parse の引数の型",
            LanguageVersion.CSharp73
        );

    private static Form MultiFieldForm =>
        new(
            "MultiFieldValueObject",
            "[ValueObject] public sealed partial class Range { public static Result<Range, string> Parse(int low, int high) … }。generator が引数ごとの property の Low と High、private コンストラクタ、Deconstruct、等価、Range { Low = 1, High = 2 } の ToString を作る",
            LanguageVersion.CSharp73
        );

    private static Form ShapeForm =>
        new(
            "SealedPartialWithoutWritablePaths",
            "sealed partial class で基底型を持たず、宣言するコンストラクタ、書き込める member、生成する Value と field の property と同じ名前の別の member を持たない",
            LanguageVersion.CSharp73
        );

    private static Form ConstructionForm =>
        new(
            "ConstructionThroughParse",
            "Email.Parse(raw)。宣言の外の new Email(raw) は 024 の error",
            LanguageVersion.CSharp73
        );

    private static Form StructForm =>
        new(
            "ValueObjectStruct",
            "[ValueObject] public readonly partial struct Meters { public static Result<Meters, LengthError> Parse(double value) … }",
            LanguageVersion.CSharp73
        );
}
