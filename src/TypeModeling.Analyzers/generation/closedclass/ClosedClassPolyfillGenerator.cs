using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.ClosedClass;

/// <summary>C# 15 の closed の宣言に compiler が要る属性を実行時ライブラリに無い target へ足す generator</summary>
/// <remarks>
/// compiler による closed の class への IsClosedType 属性とそのコンストラクタへの CompilerFeatureRequired 属性の付与
/// closed の宣言がある compilation での足りない定義だけの追加
/// 理由: .NET 10 での IsClosedType 属性の欠如と netstandard2.0 での両方の欠如
/// </remarks>
[Generator]
public sealed class ClosedClassPolyfillGenerator : IIncrementalGenerator
{
    /// <summary>生成 source の hint 名</summary>
    private const string HintName = "TypeModeling.ClosedClassPolyfill.g.cs";

    /// <summary>コンストラクタに付く CompilerFeatureRequired 属性の metadata 名</summary>
    private const string CompilerFeatureRequiredMetadataName =
        "System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute";

    /// <summary>closed の宣言の有無と足りない定義から polyfill を作る pipeline の登録</summary>
    /// <param name="context">incremental generator の初期化 context</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var declaresClosed = context
            .SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => IsClosedDeclaration(node),
                transform: static (_, _) => true
            )
            .Collect()
            .Select(static (found, _) => !found.IsEmpty);
        var missing = declaresClosed
            .Combine(context.CompilationProvider)
            .Select(
                static (pair, _) =>
                    pair.Left
                        ? new Missing(
                            !CompilerFinds(
                                pair.Right,
                                ClosedTypeSet.IsClosedTypeAttributeMetadataName
                            ),
                            !CompilerFinds(pair.Right, CompilerFeatureRequiredMetadataName)
                        )
                        : default
            );
        context.RegisterSourceOutput(missing, static (production, need) =>
        {
            if (!need.IsClosedType && !need.CompilerFeatureRequired)
                return;

            production.AddSource(EmbeddedAttributeSource.HintName, EmbeddedAttributeSource.Text);
            production.AddSource(HintName, Source(need));
        });
    }

    /// <summary>closed の修飾子を持つ class か record class の宣言かの判定</summary>
    /// <param name="node">判定する構文</param>
    /// <returns>closed の修飾子を持つ class か record class の宣言なら true</returns>
    /// <remarks>C# 15 を扱う Roslyn でだけの発見
    /// 理由: closed を知らない Roslyn での修飾子としての非解析</remarks>
    private static bool IsClosedDeclaration(SyntaxNode node) =>
        node
            is ClassDeclarationSyntax
                or RecordDeclarationSyntax { ClassOrStructKeyword.ValueText: not "struct" }
        && ((TypeDeclarationSyntax)node).Modifiers.Any(modifier => modifier.ValueText == "closed");

    /// <summary>compiler が自分の付ける属性の定義を見つけるかの判定</summary>
    /// <param name="compilation">判定する compilation</param>
    /// <param name="metadataName">属性の metadata 名</param>
    /// <returns>compilation か core library に定義がある場合と使える定義を持つ参照先が一つだけの場合に true</returns>
    /// <remarks>
    /// Roslyn の well-known の型の探し方と同じ順序と条件
    /// 使える定義は Embedded 属性の無い可視の型で extern alias だけの参照先を除いたもの
    /// 使える定義を持つ参照先が二つ以上での compiler の多義の error
    /// </remarks>
    private static bool CompilerFinds(Compilation compilation, string metadataName)
    {
        var coreLibrary = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        var usableReferences = 0;
        foreach (var type in compilation.GetTypesByMetadataName(metadataName))
        {
            if (!compilation.IsSymbolAccessibleWithin(type, compilation.Assembly))
                continue;

            var assembly = type.ContainingAssembly;
            if (
                SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly)
                || SymbolEqualityComparer.Default.Equals(assembly, coreLibrary)
            )
                return true;

            if (
                !ClosedTypeSet.HasAttribute(type, EmbeddedAttributeSource.MetadataName)
                && IsInGlobalNamespaceAlias(compilation, assembly)
            )
                usableReferences++;
        }

        return usableReferences == 1;
    }

    /// <summary>参照先の型を extern alias 無しで参照できるかの判定</summary>
    /// <param name="compilation">参照する compilation</param>
    /// <param name="assembly">参照先の assembly</param>
    /// <returns>別名が無いか global の別名も持つ参照なら true</returns>
    private static bool IsInGlobalNamespaceAlias(
        Compilation compilation,
        IAssemblySymbol assembly
    ) =>
        compilation.GetMetadataReference(assembly)?.Properties.Aliases
            is not { IsDefaultOrEmpty: false } aliases
        || aliases.Contains(MetadataReferenceProperties.GlobalAlias);

    /// <summary>足りない定義の source</summary>
    /// <param name="need">足りない定義</param>
    /// <returns>Embedded 属性を付けた internal の定義</returns>
    private static string Source(Missing need)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("namespace System.Runtime.CompilerServices");
        builder.AppendLine("{");
        if (need.IsClosedType)
            builder.Append(
                """
                    /// <summary>C# 15 の closed の class を示す属性</summary>
                    [global::Microsoft.CodeAnalysis.Embedded]
                    [global::System.AttributeUsage(global::System.AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
                    internal sealed class IsClosedTypeAttribute : global::System.Attribute
                    {
                    }

                """
            );
        if (need.CompilerFeatureRequired)
            builder.Append(
                """
                    /// <summary>member を正しく扱うのに compiler が要る機能を示す属性</summary>
                    [global::Microsoft.CodeAnalysis.Embedded]
                    [global::System.AttributeUsage(global::System.AttributeTargets.All, AllowMultiple = true, Inherited = false)]
                    internal sealed class CompilerFeatureRequiredAttribute : global::System.Attribute
                    {
                        /// <summary>機能の名前を持つ属性の構築</summary>
                        /// <param name="featureName">compiler が要る機能の名前</param>
                        public CompilerFeatureRequiredAttribute(string featureName)
                        {
                            FeatureName = featureName;
                        }

                        /// <summary>compiler が要る機能の名前</summary>
                        public string FeatureName { get; }

                        /// <summary>機能を知らない compiler が member を使ってよいか</summary>
                        public bool IsOptional { get; set; }
                    }

                """
            );
        builder.AppendLine("}");
        return builder.ToString();
    }

    /// <summary>compilation に足りない定義</summary>
    /// <param name="IsClosedType">IsClosedType 属性の不足</param>
    /// <param name="CompilerFeatureRequired">CompilerFeatureRequired 属性の不足</param>
    private readonly record struct Missing(bool IsClosedType, bool CompilerFeatureRequired);
}
