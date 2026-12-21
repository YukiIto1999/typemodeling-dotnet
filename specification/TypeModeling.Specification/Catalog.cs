using System.Reflection;

namespace TypeModeling.Specification;

/// <summary>仕様の全体</summary>
/// <param name="Capabilities">能力と、それを置く field</param>
/// <param name="Diagnostics">診断と、それを置く field</param>
/// <param name="CodeFixes">code fix と、それを置く field</param>
/// <param name="Sources">参照の文書と、それを置く field</param>
/// <param name="Sections">参照の文書ごとの節の anchor の一覧</param>
/// <param name="Exclusions">どの能力にも写さない節</param>
public sealed record SpecificationModel(
    IReadOnlyList<Entry<Capability>> Capabilities,
    IReadOnlyList<Entry<DiagnosticSpec>> Diagnostics,
    IReadOnlyList<Entry<CodeFixSpec>> CodeFixes,
    IReadOnlyList<Entry<Source>> Sources,
    IReadOnlyDictionary<Source, IReadOnlyList<string>> Sections,
    IReadOnlyList<Exclusion> Exclusions
);

/// <summary>仕様の要素と、それを置く field</summary>
/// <typeparam name="T">要素の型</typeparam>
/// <param name="Holder">field を宣言する static class の名前</param>
/// <param name="Field">field の名前</param>
/// <param name="Value">要素</param>
public sealed record Entry<T>(string Holder, string Field, T Value);

/// <summary>この assembly に書いた仕様</summary>
/// <remarks>
/// 要素は、この assembly の static class の public static readonly field に置く。
/// 一覧は field を全て集めるので、置き場の class を一覧へ登録し忘れることはない。
/// 節の一覧は references/{Source.Id}.sections を埋め込んだ resource から読む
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
            sources.ToDictionary(entry => entry.Value, entry => (IReadOnlyList<string>)ReadSections(entry.Value)),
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
                .Select(field => new Entry<T>(field.DeclaringType!.Name, field.Name, (T)field.GetValue(null)!)),
        ];

    /// <summary>節の一覧の resource の行から anchor を読む</summary>
    /// <remarks>行は「anchor TAB 表題」。空行と # で始まる行は読まない。resource が無ければ空の一覧にする</remarks>
    private static string[] ReadSections(Source source)
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream($"references/{source.Id}.sections");
        if (stream is null)
        {
            return [];
        }

        using var reader = new StreamReader(stream);
        return
        [
            .. reader
                .ReadToEnd()
                .Split('\n')
                .Select(line => line.TrimEnd('\r'))
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .Select(line => line.Split('\t')[0]),
        ];
    }
}
