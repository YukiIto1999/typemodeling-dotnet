using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Testing.Labels;
using TypeModeling.Testing.Tests.Closure;

namespace TypeModeling.Testing.Tests.Labels;

/// <summary>repository のコメントのラベルの規約の検査の検証</summary>
[Verifies(typeof(TestingCapabilities), nameof(TestingCapabilities.CommentLabels))]
public sealed class CommentLabelConformanceTests
{
    /// <summary>git の除外の外の全ての書式の file の違反の位置と本文と種類</summary>
    /// <returns>違反の報告の検証の完了</returns>
    [Test]
    public async Task Violations_name_the_file_the_line_the_text_and_the_issue()
    {
        using var repository = new Repository(
            (".gitignore", "generated/\n"),
            ("generated/Api.cs", "// 値を返す。"),
            ("src/Copy.cs", "class Copy { }\n// 値を返す。\n// 値の写し"),
            ("web/copy.ts", "/** 入力の検証 出力の整形 */"),
            ("README.md", "値を返す。")
        );
        await GitRepository.InitializeAsync(repository.Root);

        await Assert
            .That(await ViolationsAsync(repository))
            .IsEquivalentTo([
                "src/Copy.cs:2: 値を返す。 (punctuation, predicate ending)",
                "web/copy.ts:1: 入力の検証 出力の整形 (space for punctuation)",
            ]);
    }

    /// <summary>理由のある file と directory の除外の対象からの除外</summary>
    /// <returns>除外の検証の完了</returns>
    [Test]
    public async Task Excluded_files_and_directories_are_not_read()
    {
        using var repository = new Repository(
            ("contracts/generated/api.ts", "// 値を返す。"),
            ("contracts/generated.ts", "// 値の写し。"),
            ("tools/vendored.sh", "# 値を返す。")
        );

        await Assert
            .That(
                await ViolationsAsync(
                    repository,
                    ("contracts/generated/", "generator の出力"),
                    ("tools/vendored.sh", "外部の script の写し")
                )
            )
            .IsEquivalentTo(["contracts/generated.ts:1: 値の写し。 (punctuation)"]);
    }

    /// <summary>覆う file の無い除外と理由の無い除外の報告</summary>
    /// <returns>除外の表の検証の完了</returns>
    [Test]
    public async Task A_stale_exclusion_and_an_exclusion_without_justification_are_reported()
    {
        using var repository = new Repository(("src/copy.ts", "// 値の写し"));

        await Assert
            .That(
                await ViolationsAsync(
                    repository,
                    ("removed/", "消した directory"),
                    ("src/copy.ts", " ")
                )
            )
            .IsEquivalentTo([
                "removed/: exclusion is stale because it covers no file of the repo",
                "src/copy.ts: exclusion has no justification",
            ]);
    }

    /// <summary>一時の repository の違反</summary>
    /// <param name="repository">一時の repository</param>
    /// <param name="exclusions">除外する相対パスと理由</param>
    /// <returns>違反一覧</returns>
    private static Task<IReadOnlyList<string>> ViolationsAsync(
        Repository repository,
        params (string Path, string Reason)[] exclusions
    ) =>
        CommentLabelConformance.ViolationsAsync(
            repository.Root,
            exclusions.ToDictionary(
                exclusion => exclusion.Path,
                exclusion => exclusion.Reason,
                StringComparer.Ordinal
            ),
            CancellationToken.None
        );

    /// <summary>file を置いた一時の repository</summary>
    private sealed class Repository : IDisposable
    {
        /// <summary>一時の directory への file の書き込み</summary>
        /// <param name="files">相対パスと本文</param>
        internal Repository(params (string Path, string Text)[] files)
        {
            foreach (var file in files)
            {
                var path = Path.Combine(Root, file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, file.Text);
            }
        }

        /// <summary>repository root</summary>
        internal string Root { get; } =
            Directory.CreateTempSubdirectory("typemodeling-labels-").FullName;

        /// <summary>directory の削除</summary>
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
