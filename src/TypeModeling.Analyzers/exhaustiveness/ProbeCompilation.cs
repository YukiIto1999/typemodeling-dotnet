using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>試験の tree に差し替える元の compilation</summary>
/// <remarks>
/// 試験の switch 式での C# 9 の pattern(and・not)の使用
/// C# 7.3 の switch 文の試験での switch 式そのものの使用
/// C# 9 より古い版の compilation での全ての tree の版を上げた写しの一度だけの作成とその写しでの試験
/// 理由: compilation の tree の版の一致の要求
/// </remarks>
public sealed class ProbeCompilation
{
    /// <summary>試験に要る最低の版</summary>
    private const LanguageVersion ProbeVersion = LanguageVersion.CSharp9;

    /// <summary>元の compilation</summary>
    private readonly Compilation compilation;

    /// <summary>版を上げた写しと元の tree から写しの tree への対応
    /// 版を上げなくてよい compilation での作成の省略</summary>
    private readonly Lazy<(
        Compilation Compilation,
        ImmutableDictionary<SyntaxTree, SyntaxTree> Trees
    )> raised;

    /// <summary>元の compilation からの作成</summary>
    /// <param name="compilation">解析する compilation</param>
    public ProbeCompilation(Compilation compilation)
    {
        this.compilation = compilation;
        raised = new Lazy<(Compilation, ImmutableDictionary<SyntaxTree, SyntaxTree>)>(Raise);
    }

    /// <summary>元の tree を書き換えた root の試験の tree に差し替えた semantic model</summary>
    /// <param name="tree">元の compilation の tree</param>
    /// <param name="root">元の tree の root を書き換えた root</param>
    /// <returns>試験の tree の semantic model</returns>
    internal SemanticModel Replace(SyntaxTree tree, SyntaxNode root)
    {
        if (!NeedsRaise(tree.Options))
        {
            var probeTree = tree.WithRootAndOptions(root, tree.Options);
            return compilation.ReplaceSyntaxTree(tree, probeTree).GetSemanticModel(probeTree);
        }

        var (raisedCompilation, trees) = raised.Value;
        var raisedTree = trees[tree];
        var raisedProbeTree = raisedTree.WithRootAndOptions(root, raisedTree.Options);
        return raisedCompilation
            .ReplaceSyntaxTree(raisedTree, raisedProbeTree)
            .GetSemanticModel(raisedProbeTree);
    }

    /// <summary>試験の版に上げなければならない parse の設定かの判定</summary>
    /// <param name="options">tree の parse の設定</param>
    /// <returns>C# 9 より古い版なら true</returns>
    private static bool NeedsRaise(ParseOptions options) =>
        options is CSharpParseOptions { LanguageVersion: < ProbeVersion };

    /// <summary>全ての tree の版を上げた compilation の写し</summary>
    /// <returns>写しと元の tree から写しの tree への対応</returns>
    /// <remarks>root を取り直さない設定だけの差し替え
    /// 理由: 既に parse 済みの tree</remarks>
    private (Compilation, ImmutableDictionary<SyntaxTree, SyntaxTree>) Raise()
    {
        var trees = compilation.SyntaxTrees.ToImmutableDictionary(
            tree => tree,
            tree =>
                tree.WithRootAndOptions(
                    tree.GetRoot(),
                    ((CSharpParseOptions)tree.Options).WithLanguageVersion(ProbeVersion)
                )
        );
        var copy = compilation
            .RemoveAllSyntaxTrees()
            .AddSyntaxTrees(compilation.SyntaxTrees.Select(tree => trees[tree]));
        return (copy, trees);
    }
}
