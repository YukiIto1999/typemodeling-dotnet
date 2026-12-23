using System.Reflection;

namespace TypeModeling.Specification;

/// <summary>仕様の全体</summary>
/// <param name="Capabilities">能力とその置き場の field</param>
/// <param name="Diagnostics">診断とその置き場の field</param>
/// <param name="CodeFixes">code fix とその置き場の field</param>
/// <param name="Sources">参照の文書とその置き場の field</param>
/// <param name="Sections">参照の文書ごとの節の一覧
/// resource が無いときの null</param>
/// <param name="Exclusions">どの能力にも写さない節</param>
public sealed record SpecificationModel(
    IReadOnlyList<Entry<Capability>> Capabilities,
    IReadOnlyList<Entry<DiagnosticSpec>> Diagnostics,
    IReadOnlyList<Entry<CodeFixSpec>> CodeFixes,
    IReadOnlyList<Entry<Source>> Sources,
    IReadOnlyDictionary<Source, SectionList?> Sections,
    IReadOnlyList<Exclusion> Exclusions
);

/// <summary>仕様の要素とその置き場の field</summary>
/// <typeparam name="T">要素の型</typeparam>
/// <param name="Holder">field を宣言する static class の名前</param>
/// <param name="Field">field の名前</param>
/// <param name="Value">要素</param>
public sealed record Entry<T>(string Holder, string Field, T Value);

/// <summary>この assembly に書いた仕様</summary>
/// <remarks>
/// 要素の置き場: この assembly の static class の public static readonly field
/// 一覧が field を全て集めるので置き場の class の一覧への登録漏れの無い形
/// 節の一覧の読み取り元: references/{Source.Id}.sections を埋め込んだ resource
/// </remarks>
public static class Catalog
{
    /// <summary>この assembly に書いた仕様の全体</summary>
    public static SpecificationModel Current { get; } = Load();

    private static SpecificationModel Load()
    {
        var sources = Collect<Source>();
        return new SpecificationModel(
            Collect<Capability>(),
            Collect<DiagnosticSpec>(),
            Collect<CodeFixSpec>(),
            sources,
            sources.ToDictionary(entry => entry.Value, entry => ReadSections(entry.Value)),
            Collect<IReadOnlyList<Exclusion>>().SelectMany(entry => entry.Value).ToArray()
        );
    }

    private static Entry<T>[] Collect<T>()
        where T : class =>
        [
            .. typeof(Catalog)
                .Assembly.GetTypes()
                .Where(type => type is { IsAbstract: true, IsSealed: true })
                .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
                .Where(field => field.FieldType == typeof(T))
                .Select(field => new Entry<T>(
                    field.DeclaringType!.Name,
                    field.Name,
                    (T)field.GetValue(null)!
                )),
        ];

    private static SectionList? ReadSections(Source source)
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream(
            $"references/{source.Id}.sections"
        );
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return SectionList.Parse(reader.ReadToEnd());
    }
}
