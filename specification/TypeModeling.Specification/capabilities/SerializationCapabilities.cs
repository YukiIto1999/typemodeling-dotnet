namespace TypeModeling.Specification;

/// <summary>直列化の能力</summary>
public static partial class SerializationCapabilities
{
    /// <summary>共有する前に読み取り専用にする JSON の設定</summary>
    public static readonly Capability FrozenOptions = new("Serialization.FrozenOptions")
    {
        Group = Group.Serialization,
        Aspect = Aspect.Api,
        LibraryRationale =
            "static に共有する JsonSerializerOptions は、最初の直列化の前に別の場所が書き換えられる。作った所で読み取り専用にして、共有の後の変更を例外にする",
        Semantics = "JSON の設定は共有する前に読み取り専用になり、同じ instance を返す",
        Bands = Spans.Everywhere(new Provision.ByLibrary(FrozenForm)),
        Verifications = [Verification.RuntimeLaws],
    };

    /// <summary>値オブジェクトの JSON</summary>
    public static readonly Capability ValueObjectJson = new("Serialization.ValueObjectJson")
    {
        Group = Group.Serialization,
        Aspect = Aspect.ConstructionAndConversion,
        LibraryRationale =
            "直列化の読み込みは構築の経路で、Parse を経ないと検証を経ない値オブジェクトができる",
        Semantics =
            "値オブジェクトは基底値の JSON で書き、複数 field の値オブジェクトは field を property に持つ JSON の object で書く。読むときは Parse を通し、失敗と、object の property の欠けと未知の名前、値のどの深さでも一つの object の中で重なる名前を JsonException にする",
        Bands = Spans.Everywhere(new Provision.ByLibrary(ValueObjectJsonForm)),
        Verifications = [Verification.Corpus, Verification.RuntimeLaws],
    };

    /// <summary>空でない列の JSON</summary>
    public static readonly Capability NonEmptyListJson = new("Serialization.NonEmptyListJson")
    {
        Group = Group.Serialization,
        Aspect = Aspect.ConstructionAndConversion,
        LibraryRationale =
            "直列化の読み込みは構築の経路で、空の配列から空の NonEmptyList ができると型の約束が破れる",
        Semantics =
            "空でない列は JSON の配列で書き、読むときは空の配列と、要素のどの深さでも一つの object の中で重なる名前を JsonException にする",
        Bands = Spans.Everywhere(new Provision.ByLibrary(NonEmptyListJsonForm)),
        Verifications = [Verification.RuntimeLaws],
    };

    private static Form FrozenForm =>
        new(
            "Frozen",
            "static readonly JsonSerializerOptions Options = FrozenJsonOptions.Frozen(new JsonSerializerOptions { … });。netstandard2.0 は System.Text.Json の package に依る",
            LanguageVersion.CSharp73
        );

    private static Form ValueObjectJsonForm =>
        new(
            "GeneratedConverter",
            "JsonSerializer.Deserialize<Email>(json, options)。generator が値オブジェクトに [JsonConverter] と、Value か field の object を書き Parse で読む converter を作る。property の名前は PropertyNamingPolicy と PropertyNameCaseInsensitive に従う",
            LanguageVersion.CSharp73
        );

    private static Form NonEmptyListJsonForm =>
        new(
            "ListConverter",
            "JsonSerializer.Deserialize<NonEmptyList<int>>(\"[1, 2]\", options)。NonEmptyList<T> が [JsonConverter] で converter の factory を持つ",
            LanguageVersion.CSharp73
        );
}
