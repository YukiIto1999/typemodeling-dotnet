using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace TypeModeling.CodeFixes.Migration;

/// <summary>移行の書き換えが共有する文書と構文の部品</summary>
internal static class MigrationSyntax
{
    /// <summary>nullable の注釈の無い文脈での型を表示する短い書式</summary>
    /// <remarks>理由: 短い書式が出す注釈への文脈の外での compiler の警告</remarks>
    private static readonly SymbolDisplayFormat Unannotated =
        SymbolDisplayFormat.MinimallyQualifiedFormat.RemoveMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    /// <summary>利用者が書いた文書の取得</summary>
    /// <param name="solution">solution</param>
    /// <param name="tree">構文木</param>
    /// <returns>文書
    /// generator の出力の構文木のときの null</returns>
    internal static Document? UserDocument(Solution solution, SyntaxTree? tree) =>
        solution.GetDocument(tree) is { } document and not SourceGeneratedDocument
            ? document
            : null;

    /// <summary>同じ範囲を持つ種類の構文の取得</summary>
    /// <typeparam name="T">構文の種類</typeparam>
    /// <param name="root">構文木の根</param>
    /// <param name="span">構文の範囲</param>
    /// <returns>範囲がちょうど一致する最も外側の構文</returns>
    internal static T Find<T>(SyntaxNode root, TextSpan span)
        where T : SyntaxNode =>
        root.FindNode(span).DescendantNodesAndSelf().OfType<T>().First(node => node.Span == span);

    /// <summary>位置で型を指す短い書き方</summary>
    /// <param name="type">型</param>
    /// <param name="model">書く文書の semantic model</param>
    /// <param name="position">書く位置</param>
    /// <returns>型の text
    /// nullable の注釈は位置の文脈で有効なときだけ</returns>
    internal static string TypeText(ITypeSymbol type, SemanticModel model, int position) =>
        type.ToMinimalDisplayString(
            model,
            position,
            model.GetNullableContext(position).AnnotationsEnabled()
                ? SymbolDisplayFormat.MinimallyQualifiedFormat
                : Unannotated
        );

    /// <summary>member の前の空行とそれに続く字下げと comment への分割</summary>
    /// <param name="trivia">member の前の trivia</param>
    /// <returns>空行の trivia と残りの trivia（Remainder）</returns>
    internal static (SyntaxTriviaList Blank, SyntaxTriviaList Remainder) SplitBlankLines(
        SyntaxTriviaList trivia
    )
    {
        var end = 0;
        for (var index = 0; index < trivia.Count && IsLayout(trivia[index]); index++)
        {
            if (trivia[index].IsKind(SyntaxKind.EndOfLineTrivia))
                end = index + 1;
        }

        return (
            SyntaxFactory.TriviaList(trivia.Take(end)),
            SyntaxFactory.TriviaList(trivia.Skip(end))
        );
    }

    /// <summary>空白か改行の trivia かの判定</summary>
    /// <param name="trivia">判定する trivia</param>
    /// <returns>空白か改行なら true</returns>
    internal static bool IsLayout(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia);

    /// <summary>宣言が使う改行の文字列</summary>
    /// <param name="node">宣言</param>
    /// <returns>宣言の最初の改行
    /// 改行が無いときの LF</returns>
    internal static string EndOfLine(SyntaxNode node) =>
        node.DescendantTrivia().FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            is { RawKind: not 0 } found
            ? found.ToString()
            : "\n";

    /// <summary>token の直前の字下げ</summary>
    /// <param name="trivia">token の前の trivia</param>
    /// <returns>最後の空白の trivia の文字列
    /// 無いときの空</returns>
    internal static string Indent(SyntaxTriviaList trivia) =>
        trivia.LastOrDefault(item => item.IsKind(SyntaxKind.WhitespaceTrivia)).ToString();

    /// <summary>別の compilation から見た型を含む同じ型かの判定</summary>
    /// <param name="left">型</param>
    /// <param name="right">型</param>
    /// <returns>同じ assembly の同じ名前の型なら true</returns>
    internal static bool Same(ITypeSymbol? left, ITypeSymbol? right) =>
        left is not null
        && right is not null
        && (
            SymbolEqualityComparer.Default.Equals(left.OriginalDefinition, right.OriginalDefinition)
            || (
                left.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                    == right.OriginalDefinition.ToDisplayString(
                        SymbolDisplayFormat.FullyQualifiedFormat
                    )
                && left.ContainingAssembly?.Name == right.ContainingAssembly?.Name
            )
        );

    /// <summary>型を宣言した project とその project を参照する project の文書</summary>
    /// <param name="solution">solution</param>
    /// <param name="project">型を宣言した project</param>
    /// <returns>利用者が書いた文書</returns>
    internal static IEnumerable<Document> DependentDocuments(
        Solution solution,
        ProjectId project
    ) =>
        new[] { project }
            .Concat(
                solution
                    .GetProjectDependencyGraph()
                    .GetProjectsThatTransitivelyDependOnThisProject(project)
            )
            .SelectMany(id => solution.GetProject(id)!.Documents);
}
