using System;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.Analyzers.Diagnostics.Guard;

/// <summary>TypeModeling の診断を無効にする #pragma warning disable の検出</summary>
/// <remarks>
/// restore で範囲を閉じた抑止も、その範囲で約束を黙って外すので報告する。
/// 有効でない directive、TypeModeling の診断を指定しない directive、既定で無効の診断の directive は許す。
/// disable も restore も無い directive は compiler が CS1634 を出して無視するので数えない
/// </remarks>
internal static class PragmaGuard
{
    /// <summary>TypeModeling の診断を無効にする disable の報告</summary>
    /// <param name="tree">検査する syntax tree</param>
    /// <param name="report">位置と message を受け取る処理</param>
    /// <param name="cancellationToken">中止 token</param>
    internal static void Scan(
        SyntaxTree tree,
        Action<Location, string> report,
        CancellationToken cancellationToken
    )
    {
        var file = Path.GetFileName(tree.FilePath);
        var root = tree.GetCompilationUnitRoot(cancellationToken);
        for (
            var directive = root.GetFirstDirective();
            directive is not null;
            directive = directive.GetNextDirective()
        )
        {
            if (
                directive is not PragmaWarningDirectiveTriviaSyntax { IsActive: true } pragma
                || pragma.DisableOrRestoreKeyword.IsMissing
                || !pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)
            )
                continue;

            var ids = Ids(pragma);
            if (ids.Length == 0)
                report(
                    pragma.GetLocation(),
                    $"{file} の #pragma warning disable が全ての診断を無効にしている"
                );
            foreach (
                var id in ids.Where(GuardedDiagnostics.IsGuarded)
                    .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            )
                report(
                    pragma.GetLocation(),
                    $"{file} の #pragma warning disable が '{id}' を無効にしている"
                );
        }
    }

    /// <summary>disable の directive が指定する診断の ID の取り出し</summary>
    /// <param name="pragma">取り出す directive</param>
    /// <returns>指定された ID。全ての診断が対象なら空</returns>
    private static string[] Ids(PragmaWarningDirectiveTriviaSyntax pragma)
    {
        const string keyword = "disable";
        var text = pragma.ToString();
        var values = text.Substring(
            text.IndexOf(keyword, StringComparison.Ordinal) + keyword.Length
        );
        var comment = values.IndexOf("//", StringComparison.Ordinal);
        if (comment >= 0)
            values = values.Substring(0, comment);
        return values.Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    }
}
