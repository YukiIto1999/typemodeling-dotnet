using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>試験の tree に差し替える元の compilation</summary>
/// <remarks>
/// 試験の switch 式は C# 9 の pattern(and、not)を使い、C# 7.3 の switch 文の試験は switch 式そのものを使う。
/// compilation の tree は全て同じ版でなければならないので、C# 9 より古い版の compilation では全ての tree の版を上げた写しを一度だけ作り、試験はその写しで行う
/// </remarks>
internal sealed class ProbeCompilation
{
    /// <summary>試験に要る最低の版</summary>
    private const LanguageVersion ProbeVersion = LanguageVersion.CSharp9;

    /// <summary>元の compilation</summary>
    private readonly Compilation compilation;

    /// <summary>版を上げた写しと、元の tree から写しの tree への対応。版を上げなくてよい compilation では作らない</summary>
    private readonly Lazy<(Compilation Compilation, ImmutableDictionary<SyntaxTree, SyntaxTree> Trees)> raised;

    /// <summary>元の compilation からの作成</summary>
    /// <param name="compilation">解析する compilation</param>
    internal ProbeCompilation(Compilation compilation)
    {
        this.compilation = compilation;
        raised = new Lazy<(Compilation, ImmutableDictionary<SyntaxTree, SyntaxTree>)>(Raise);
    }

    /// <summary>元の tree を、書き換えた root の試験の tree に差し替えた semantic model</summary>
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
        return raisedCompilation.ReplaceSyntaxTree(raisedTree, raisedProbeTree).GetSemanticModel(raisedProbeTree);
    }

    /// <summary>試験の版に上げなければならない parse の設定かの判定</summary>
    /// <param name="options">tree の parse の設定</param>
    /// <returns>C# 9 より古い版なら true</returns>
    private static bool NeedsRaise(ParseOptions options) =>
        options is CSharpParseOptions { LanguageVersion: < ProbeVersion };

    /// <summary>全ての tree の版を上げた compilation の写し</summary>
    /// <returns>写しと、元の tree から写しの tree への対応</returns>
    /// <remarks>tree は既に parse 済みなので root を取り直さず、設定だけを替える</remarks>
    private (Compilation, ImmutableDictionary<SyntaxTree, SyntaxTree>) Raise()
    {
        var trees = compilation.SyntaxTrees.ToImmutableDictionary(
            tree => tree,
            tree => tree.WithRootAndOptions(
                tree.GetRoot(),
                ((CSharpParseOptions)tree.Options).WithLanguageVersion(ProbeVersion)));
        var copy = compilation.RemoveAllSyntaxTrees().AddSyntaxTrees(compilation.SyntaxTrees.Select(tree => trees[tree]));
        return (copy, trees);
    }
}
