using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;

namespace TypeModeling.Specification.Tests;

/// <summary>参照の文書からの節の取り出しと節の一覧のファイルへの書き出しと読み取りの確認</summary>
public sealed class OutlineTests
{
    /// <summary>
    /// Markdown の全ての段の見出しの GitHub と mdBook の anchor 化
    /// fence の中と字下げした行の見出しからの除外
    /// 参照の link の label の定義があるときだけの文への変換
    /// </summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Markdown_headings_become_the_anchors_the_renderers_generate()
    {
        const string text = """
            # Title
            ## Summary
            ```c#
            # not a heading
            #nullable enable
            ```
            ## [Resolved] Is `union_type` a *record*?
            ### Summary
            ## Link to [the spec](../spec.md) and some_name
            ## Custom {#own-id}
            ## Uses [items] and [a reference][ref]
                ## indented code
            ~~~~
            ```
            ## inside a tilde fence
            ~~~~
            ## Closing hashes ##

            [items]: items.md
            ```
            [ref]: not-a-definition-inside-a-fence.md
            ```
            """;

        await Assert
            .That(Lines(MarkdownOutline.Read(text)))
            .IsEqualTo(
                """
                title	Title
                summary	Summary
                resolved-is-union_type-a-record	[Resolved] Is union_type a record?
                summary-1	Summary
                link-to-the-spec-and-some_name	Link to the spec and some_name
                own-id	Custom
                uses-items-and-a-referenceref	Uses items and [a reference][ref]
                closing-hashes	Closing hashes
                """
            );
    }

    /// <summary>Rust reference の rule の id="r-識別子" の anchor
    /// 表題: 直後の見出しか段落の最初の文
    /// 文の無い rule の表題: 識別子</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Rust_reference_rules_become_anchors_with_their_first_sentence()
    {
        const string text = """
            r[patterns]
            # Patterns

            r[patterns.syntax]
            ```grammar,patterns
            Pattern -> `|`? PatternNoTopAlt
            ```

            r[patterns.intro]
            Patterns are used to match values against structures and to,
            optionally, bind variables to values inside these structures. They are also used.

            r[type.never.intro]
            The never type `!` is a type with no values, e.g. `loop {}`. It is used.

            r[patterns.edition2024]
            > [!EDITION-2024]
            > Before the 2024 edition, [bindings][binding] may be *mutable*.

            r[patterns.list]
            * A `_` pattern matches anything
            r[patterns.adjacent]
            The rule ends here
            """;

        await Assert
            .That(Lines(RustReferenceOutline.Read(text)))
            .IsEqualTo(
                """
                r-patterns	Patterns
                r-patterns.syntax	patterns.syntax
                r-patterns.intro	Patterns are used to match values against structures and to, optionally, bind variables to values inside these structures.
                r-type.never.intro	The never type ! is a type with no values, e.g. loop {}.
                r-patterns.edition2024	Before the 2024 edition, bindings may be mutable.
                r-patterns.list	A _ pattern matches anything
                r-patterns.adjacent	The rule ends here
                """
            );
    }

    /// <summary>signature file の値のそれを宣言した module の名前での区別</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task FSharp_signature_values_are_qualified_by_their_module()
    {
        const string text = """
            namespace Microsoft.FSharp.Core

            [<RequireQualifiedAccess>]
            module Option =
                /// <summary>val in a comment</summary>
                [<CompiledName("Map")>]
                val inline map: mapping: ('T -> 'U) -> option: 'T option -> 'U option

                val get: option: 'T option -> 'T

            module ValueOption =
                val inline map3:
                    mapping: ('T1 -> 'T2 -> 'T3 -> 'U) ->
                    voption1: 'T1 voption ->
                        'U voption
                val inline bind: binder: ('T -> 'U voption) -> voption: 'T voption -> 'U voption
            """;

        await Assert
            .That(Lines(FSharpSignatureOutline.Read(text)))
            .IsEqualTo(
                """
                Option.map	val inline map: mapping: ('T -> 'U) -> option: 'T option -> 'U option
                Option.get	val get: option: 'T option -> 'T
                ValueOption.map3	val inline map3: mapping: ('T1 -> 'T2 -> 'T3 -> 'U) -> voption1: 'T1 voption -> 'U voption
                ValueOption.bind	val inline bind: binder: ('T -> 'U voption) -> voption: 'T voption -> 'U voption
                """
            );
    }

    /// <summary>rustdoc の page からの variant・固有の method・trait の実装の読み取りと auto trait の実装の読み飛ばし</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task RustDoc_items_carry_their_impl_and_stability()
    {
        const string html = """
            <h2 id="variants"></h2><section id="variant.None" class="variant"><span class="since rightside">1.0.0</span></section>
            <h2 id="implementations"></h2><div id="implementations-list">
            <section id="impl-Option%3CT%3E" class="impl"></section>
            <section id="method.map" class="method"><span class="since">1.0.0</span></section>
            <section id="method.zip_with" class="method"></section><div class="stab unstable"><span class="since">x</span></div>
            <section id="impl-Option%3C%26T%3E-1" class="impl"></section>
            <section id="method.copied-1" class="method"><span class="since">1.35.0</span></section></div>
            <h2 id="trait-implementations"></h2><div id="trait-implementations-list">
            <section id="impl-Clone-for-Option%3CT%3E" class="impl"><span class="since">1.0.0</span></section>
            <section id="method.clone" class="method"><span class="since">1.0.0</span></section>
            <section id="impl-Try-for-Option%3CT%3E" class="impl"></section></div>
            <div id="synthetic-implementations-list"><section id="impl-Send-for-Option%3CT%3E" class="impl"><span class="since">1.0.0</span></section></div>
            """;

        await Assert
            .That(Lines(RustDocOutline.Read(html)))
            .IsEqualTo(
                """
                variant.None	None
                method.map	map (impl Option<T>)
                method.zip_with	zip_with (impl Option<T>) [unstable]
                method.copied-1	copied (impl Option<&T>)
                impl-Clone-for-Option%3CT%3E	impl Clone for Option<T>
                impl-Try-for-Option%3CT%3E	impl Try for Option<T> [unstable]
                """
            );
    }

    /// <summary>書いた節の一覧の読み取りで戻る取得した場所・版・anchor</summary>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task A_formatted_section_list_reads_back()
    {
        var location = Sample.Snapshot.Location!;
        var list = SectionList.Parse(
            SectionList.Format(
                Sample.Reference,
                location,
                "0123",
                [new("a", "A\tB"), new("b", "B")]
            )
        );

        await Assert
            .That((list.Location, list.Revision, string.Join(' ', list.Anchors)))
            .IsEqualTo((location, "0123", "a b"));
    }

    private static string Lines(IEnumerable<OutlineSection> sections) =>
        string.Join("\n", sections.Select(section => $"{section.Anchor}\t{section.Title}"));
}
