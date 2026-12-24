using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace TypeModeling.CodeFixes.Union;

/// <summary>union への Value の property pattern の Value の式への照合への書き換え</summary>
/// <remarks>Roslyn 5.12 が C# 15 より前の版で error にする { Value: P } の照合の対象に .Value を足した P の照合への書き換え
/// 規則は <see cref="UnionValueAccess"/></remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseUnionValueExpressionFix)), Shared]
public sealed class UseUnionValueExpressionFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "{ Value: p } の pattern を .Value への照合に書き換える";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.UseUnionValueExpression";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD027"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の照合を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override Task RegisterCodeFixesAsync(CodeFixContext context) =>
        UnionValueAccess.Register(context, Title, EquivalenceKey);
}
