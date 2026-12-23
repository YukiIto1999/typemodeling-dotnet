using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>ValueObject の標識が付いた sealed partial class と readonly partial struct への構築定型の生成</summary>
/// <remarks>基底値の型は Parse の引数の型で決まる。宣言の形の誤りは TYPMOD023 が報告するので、生成できない形には何も出力しない</remarks>
[Generator]
public sealed class ValueObjectGenerator : IIncrementalGenerator
{
    /// <summary>ValueObject の Parse 署名診断</summary>
    /// <remarks>generator の診断は SupportedDiagnostics に現れないので、診断の照合が読めるよう public の field に置く</remarks>
    public static readonly DiagnosticDescriptor ParseRule = new(
        id: "TYPMOD002",
        title: "ValueObject の Parse 署名が不適合",
        messageFormat: "型 {0} には {1} が必要。{2}",
        category: "TypeModeling",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>属性付き宣言を生成 source へ変換する pipeline の登録</summary>
    /// <param name="context">incremental generator の初期化 context</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var outputs = context.SyntaxProvider.ForAttributeWithMetadataName(
            ValueObjectContract.AttributeMetadataName,
            predicate: static (node, _) => node is ClassDeclarationSyntax or StructDeclarationSyntax,
            transform: static (attributeContext, _) => Describe(attributeContext)
        );

        context.RegisterSourceOutput(
            outputs.Where(static output => output is not null),
            static (production, output) => Produce(production, output!)
        );
    }

    /// <summary>属性付き宣言からの生成物の記述</summary>
    /// <param name="context">属性付き宣言の生成 context</param>
    /// <returns>生成 source か Parse の署名の診断。生成できない形なら null</returns>
    private static ValueObjectOutput? Describe(GeneratorAttributeSyntaxContext context)
    {
        if (
            context.TargetNode is not TypeDeclarationSyntax declaration
            || !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
            || context.TargetSymbol is not INamedTypeSymbol { IsRecord: false, TypeKind: TypeKind.Class or TypeKind.Struct } type
            || !PartialDeclaration.AllContainersArePartial(type)
        )
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var result = compilation.GetTypeByMetadataName(ValueObjectContract.ResultMetadataName);
        var parse = ValueObjectContract.Parse(type, result);
        if (parse is null)
        {
            return new ValueObjectOutput(
                null,
                declaration.Identifier.GetLocation(),
                [
                    type.Name,
                    $"public static Result<{type.Name}, TFailure> Parse(TUnderlying value)",
                    ValueObjectParseProblem.Reason(type, result),
                ]
            );
        }

        var target = new ValueObjectTarget(
            type,
            parse.Parameters[0].Type,
            declaration.SyntaxTree.Options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp8 }
        );
        return new ValueObjectOutput(ValueObjectClassSource.Build(target, compilation), Location.None, []);
    }

    /// <summary>生成 source か診断の出力</summary>
    /// <param name="production">source 生成 context</param>
    /// <param name="output">生成物の記述</param>
    private static void Produce(SourceProductionContext production, ValueObjectOutput output)
    {
        if (output.Source is null)
        {
            production.ReportDiagnostic(
                Diagnostic.Create(ParseRule, output.Location, output.MessageArguments)
            );
            return;
        }

        production.AddSource(output.Source.HintName, output.Source.Text);
    }
}

/// <summary>値オブジェクトの生成物</summary>
/// <param name="Source">生成 source。Parse の署名が定まらなければ null</param>
/// <param name="Location">Parse の署名の診断の位置</param>
/// <param name="MessageArguments">Parse の署名の診断の文の引数</param>
internal sealed record ValueObjectOutput(GeneratedSource? Source, Location Location, object[] MessageArguments);

/// <summary>生成する値オブジェクトの型と基底値</summary>
/// <param name="Type">値オブジェクトの型</param>
/// <param name="Underlying">基底値の型</param>
/// <param name="Annotations">nullable の注釈を書ける(C# 8 以上)</param>
internal sealed record ValueObjectTarget(INamedTypeSymbol Type, ITypeSymbol Underlying, bool Annotations)
{
    /// <summary>型を書く、nullable の注釈を保つ完全修飾の書式</summary>
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>struct の値オブジェクトか</summary>
    internal bool IsStruct => Type.TypeKind == TypeKind.Struct;

    /// <summary>型引数を含む自身の型の名前</summary>
    internal string Self => PartialDeclaration.Name(Type);

    /// <summary>基底値の型の名前</summary>
    internal string UnderlyingName => Underlying.ToDisplayString(TypeFormat);

    /// <summary>null を取りうる参照に付ける注釈。C# 8 より前は空</summary>
    internal string Maybe => Annotations ? "?" : "";

    /// <summary>自身を引数に取るときの型の名前。class では null を取りうる</summary>
    internal string SelfOrNull => IsStruct ? Self : Self + Maybe;

    /// <summary>受け手の基底値を読む式</summary>
    /// <param name="receiver">値オブジェクトの式</param>
    /// <returns>struct では parse 済みかを確かめない field、class では Value の読み出し</returns>
    internal string Raw(string receiver) => IsStruct ? $"{receiver}.typeModelingValue" : $"{receiver}.Value";

    /// <summary>生成した member に付ける属性の行</summary>
    internal static readonly string Generated = "    " + GeneratedCode.Attribute;

    /// <summary>基底値が string か</summary>
    internal bool UnderlyingIsString => Underlying.SpecialType == SpecialType.System_String;

    /// <summary>型引数を省いた、typeof に書く開いた型の名前</summary>
    /// <returns>global::Ns.Outer&lt;&gt;.Box&lt;,&gt; の形の名前</returns>
    internal string OpenName()
    {
        var chain = new List<INamedTypeSymbol>();
        for (var current = Type; current is not null; current = current.ContainingType)
            chain.Insert(0, current);

        var prefix = Type.ContainingNamespace.IsGlobalNamespace
            ? "global::"
            : Type.ContainingNamespace.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ".";
        return prefix + string.Join(".", chain.Select(static part =>
            PartialDeclaration.Escape(part.Name) + (part.Arity == 0 ? "" : "<" + new string(',', part.Arity - 1) + ">")));
    }

    /// <summary>利用者が引数なしの ToString を宣言したか</summary>
    internal bool DeclaresToString =>
        Type.GetMembers("ToString").Any(static member => member is IMethodSymbol { Parameters.IsEmpty: true, IsStatic: false });
}
