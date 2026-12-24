namespace TypeModeling.Specification;

/// <summary>rustdoc の型の page からの variant・固有の method・trait の実装の節としての取り出し</summary>
/// <remarks>
/// 読む section: variant は id="variants" から id="implementations" まで・固有の method は id="implementations-list" から
/// id="trait-implementations" まで・trait の実装は id="trait-implementations-list" から
/// id="synthetic-implementations-list" まで
/// auto trait と blanket の実装が型ごとの意味を持たないための読み飛ばし
/// anchor: section の id
/// 安定版の印(since)が無いものの表題への [unstable] の付加
/// </remarks>
public static class RustDocOutline
{
    private const string SectionStart = "<section id=\"";
    private const string ImplPrefix = "impl-";
    private const string MethodPrefix = "method.";
    private const string VariantPrefix = "variant.";

    /// <summary>page の節の取り出し</summary>
    /// <param name="html">rustdoc の page の HTML</param>
    /// <returns>節
    /// variant・固有の method・trait の実装の順でそれぞれ page の中の順</returns>
    public static IReadOnlyList<OutlineSection> Read(string html) =>
        [
            .. Items(Region(html, "variants", "implementations"))
                .Where(item => item.Id.StartsWith(VariantPrefix, StringComparison.Ordinal))
                .Select(item => Section(item, item.Id[VariantPrefix.Length..])),
            .. Methods(Items(Region(html, "implementations-list", "trait-implementations"))),
            .. Items(Region(html, "trait-implementations-list", "synthetic-implementations-list"))
                .Where(item => item.Id.StartsWith(ImplPrefix, StringComparison.Ordinal))
                .Select(item => Section(item, Decode(item.Id))),
        ];

    /// <summary>page を build した toolchain の channel
    /// rustdoc-vars の meta の data-channel の値</summary>
    /// <remarks>/stable/ の下の page がどの安定版の page かの確認での使用</remarks>
    /// <param name="html">rustdoc の page の HTML</param>
    /// <returns>channel(安定版なら 1.92.0 のような版)
    /// rustdoc-vars か data-channel が無いときの null</returns>
    public static string? Channel(string html)
    {
        var meta = html.IndexOf("<meta name=\"rustdoc-vars\"", StringComparison.Ordinal);
        if (meta < 0)
        {
            return null;
        }

        var tag = html[meta..html.IndexOf('>', meta)];
        const string attribute = "data-channel=\"";
        var value = tag.IndexOf(attribute, StringComparison.Ordinal);
        return value > 0 && char.IsWhiteSpace(tag[value - 1])
            ? tag[(value + attribute.Length)..].Split('"')[0]
            : null;
    }

    /// <summary>固有の method
    /// 表題: method の名前とそれを持つ impl</summary>
    private static IEnumerable<OutlineSection> Methods(IEnumerable<(string Id, bool Stable)> items)
    {
        var impl = "";
        foreach (var item in items)
        {
            if (item.Id.StartsWith(ImplPrefix, StringComparison.Ordinal))
            {
                impl = Decode(item.Id);
            }
            else if (item.Id.StartsWith(MethodPrefix, StringComparison.Ordinal))
            {
                var name = item.Id[MethodPrefix.Length..].Split('-')[0];
                yield return Section(item, $"{name} ({impl})");
            }
        }
    }

    private static OutlineSection Section((string Id, bool Stable) item, string title) =>
        new(item.Id, item.Stable ? title : $"{title} [unstable]");

    /// <summary>impl の id の impl の宣言の形への復元
    /// trait と型の間の -for- の for への置き換えと重なりを避ける末尾の -1 などの除去</summary>
    private static string Decode(string id)
    {
        var body = id[ImplPrefix.Length..];
        var suffix = body.LastIndexOf('-');
        var unique =
            suffix > 0 && body[(suffix + 1)..].All(char.IsAsciiDigit) ? body[..suffix] : body;
        return "impl "
            + Uri.UnescapeDataString(unique.Replace("-for-", "+for+", StringComparison.Ordinal))
                .Replace('+', ' ');
    }

    /// <summary>区間の section の id と見出しに安定版の印があるか</summary>
    private static IEnumerable<(string Id, bool Stable)> Items(string region) =>
        region
            .Split(SectionStart)
            .Skip(1)
            .Select(chunk =>
            {
                var header = chunk.Split("</section>")[0];
                return (
                    chunk[..chunk.IndexOf('"', StringComparison.Ordinal)],
                    header.Contains("class=\"since", StringComparison.Ordinal)
                );
            });

    /// <summary>id="start" から id="end" の前までの範囲
    /// start が無いときの空と end が無いときの最後まで</summary>
    private static string Region(string html, string start, string end)
    {
        var from = html.IndexOf($"id=\"{start}\"", StringComparison.Ordinal);
        if (from < 0)
        {
            return "";
        }

        var to = html.IndexOf($"id=\"{end}\"", from + 1, StringComparison.Ordinal);
        return html[from..(to < 0 ? html.Length : to)];
    }
}
