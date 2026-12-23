using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;

namespace TypeModeling.CodeFixes.Union;

/// <summary>union の値への型の pattern の Value への型の pattern への書き換え</summary>
/// <remarks>C# 15 より前の版で union の値そのものを調べる型の pattern の C# 15 と同じ case の値への当て
/// 規則は <see cref="UnionValueAccess"/></remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddUnionValueAccessFix)), Shared]
public sealed class AddUnionValueAccessFix : CodeFixProvider
{
    /// <summary>書き換えの一文</summary>
    private const string Title = "照合の対象に .Value を足し、型の pattern を case の値へ当てる";

    /// <summary>書き換えの equivalence key</summary>
    private const string EquivalenceKey = "TypeModeling.AddUnionValueAccess";

    /// <summary>直す診断</summary>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ["TYPMOD026"];

    /// <summary>文書と solution の全ての診断の一度での修正</summary>
    /// <returns>診断ごとの書き換えをまとめる既定の FixAll</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>診断の位置の照合を書き換える code action の登録</summary>
    /// <param name="context">code fix の context</param>
    /// <returns>登録の完了</returns>
    public override Task RegisterCodeFixesAsync(CodeFixContext context) =>
        UnionValueAccess.Register(context, Title, EquivalenceKey);
}
