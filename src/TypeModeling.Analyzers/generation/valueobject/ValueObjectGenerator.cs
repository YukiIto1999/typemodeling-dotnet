using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Generation.ValueObject;

/// <summary>ValueObject の標識が付いた sealed partial class と readonly partial struct への構築定型の生成</summary>
/// <remarks>基底値の型の Parse の引数の型による決定
/// 引数が二つ以上のときの引数の列の field の列としての扱い
/// 生成できない形での出力の省略
/// 理由: 宣言の形の誤りの TYPMOD023 による報告</remarks>
[Generator]
public sealed class ValueObjectGenerator : IIncrementalGenerator
{
    /// <summary>構築定型の source の hint 名の末尾</summary>
    internal const string SourceSuffix = ".ValueObject.g.cs";

    /// <summary>ValueObject の Parse 署名診断</summary>
    /// <remarks>診断の照合が読める public の field への配置
    /// 理由: SupportedDiagnostics に現れない generator の診断</remarks>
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
            predicate: static (node, _) =>
                node is ClassDeclarationSyntax or StructDeclarationSyntax,
            transform: static (attributeContext, _) => Describe(attributeContext)
        );

        context.RegisterSourceOutput(
            outputs.Where(static output => output is not null),
            static (production, output) => Produce(production, output!)
        );
    }

    /// <summary>属性付き宣言からの生成物の記述</summary>
    /// <param name="context">属性付き宣言の生成 context</param>
    /// <returns>生成 source か Parse の署名か field の名前の診断
    /// 生成できない形なら null</returns>
    private static ValueObjectOutput? Describe(GeneratorAttributeSyntaxContext context)
    {
        if (
            context.TargetNode is not TypeDeclarationSyntax declaration
            || !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)
            || context.TargetSymbol
                is not INamedTypeSymbol
                {
                    IsRecord: false,
                    TypeKind: TypeKind.Class or TypeKind.Struct
                } type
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
                ParseRule,
                declaration.Identifier.GetLocation(),
                [
                    type.Name,
                    $"public static Result<{type.Name}, TFailure> Parse(TUnderlying value)（複数 field では Parse(T1 field1, T2 field2, …)）",
                    ValueObjectParseProblem.Reason(type, result),
                ]
            );
        }

        if (ValueObjectFieldNames.Problem(type, parse) is { } problem)
            return new ValueObjectOutput(
                null,
                ValueObjectFieldNames.Rule,
                problem.Location,
                problem.MessageArguments
            );

        var single = parse.Parameters.Length == 1;
        var target = new ValueObjectTarget(
            type,
            [
                .. parse.Parameters.Select(parameter =>
                    single
                        ? new ValueObjectField(parameter, ValueObjectContract.ValueName, "value")
                        : new ValueObjectField(
                            parameter,
                            ValueObjectContract.FieldName(parameter),
                            PartialDeclaration.Escape(parameter.Name)
                        )
                ),
            ],
            declaration.SyntaxTree.Options
                is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp8 }
        );
        return new ValueObjectOutput(
            ValueObjectClassSource.Build(target, compilation),
            null,
            Location.None,
            []
        );
    }

    /// <summary>生成 source か診断の出力</summary>
    /// <param name="production">source 生成 context</param>
    /// <param name="output">生成物の記述</param>
    private static void Produce(SourceProductionContext production, ValueObjectOutput output)
    {
        if (output.Rule is not null)
        {
            production.ReportDiagnostic(
                Diagnostic.Create(output.Rule, output.Location, output.MessageArguments)
            );
            return;
        }

        if (output.Source is null)
            return;

        production.AddSource(output.Source.HintName, output.Source.Text);
    }
}

/// <summary>値オブジェクトの生成物</summary>
/// <param name="Source">生成 source
/// 診断を出すなら null</param>
/// <param name="Rule">Parse の署名か field の名前の診断
/// 生成するなら null</param>
/// <param name="Location">診断の位置</param>
/// <param name="MessageArguments">診断の文の引数</param>
internal sealed record ValueObjectOutput(
    GeneratedSource? Source,
    DiagnosticDescriptor? Rule,
    Location Location,
    object[] MessageArguments
);

/// <summary>Parse の引数一つから作る値オブジェクトの field</summary>
/// <param name="Parameter">Parse の引数</param>
/// <param name="Name">公開する property の名前
/// 基底値一つの形では Value</param>
/// <param name="ParameterName">private コンストラクタの識別子として書く引数の名前</param>
internal sealed record ValueObjectField(
    IParameterSymbol Parameter,
    string Name,
    string ParameterName
)
{
    /// <summary>型を書く nullable の注釈を保つ完全修飾の書式</summary>
    internal static readonly SymbolDisplayFormat TypeFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
        );

    /// <summary>field の型</summary>
    internal ITypeSymbol Type => Parameter.Type;

    /// <summary>field の型の名前</summary>
    internal string TypeName => Type.ToDisplayString(TypeFormat);

    /// <summary>struct で値を持つ private の field の名前</summary>
    internal string Storage => "typeModeling" + Name;

    /// <summary>string か</summary>
    internal bool IsString => Type.SpecialType == SpecialType.System_String;

    /// <summary>JSON の null を受け取れるか</summary>
    /// <remarks>値型の Nullable のときだけと参照型の nullable の注釈を付けたときだけの null の受け取り</remarks>
    internal bool AcceptsNull =>
        Type.IsValueType
            ? Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            : Parameter.NullableAnnotation == NullableAnnotation.Annotated;
}

/// <summary>生成する値オブジェクトの型と field</summary>
/// <param name="Type">値オブジェクトの型</param>
/// <param name="Fields">Parse の引数の順の field
/// 一つなら基底値一つの形</param>
/// <param name="Annotations">C# 8 以上の言語が持つ nullable の注釈の有無</param>
internal sealed record ValueObjectTarget(
    INamedTypeSymbol Type,
    ImmutableArray<ValueObjectField> Fields,
    bool Annotations
)
{
    /// <summary>struct の値オブジェクトか</summary>
    internal bool IsStruct => Type.TypeKind == TypeKind.Struct;

    /// <summary>複数 field の形か</summary>
    internal bool IsComposite => Fields.Length > 1;

    /// <summary>基底値一つの形の基底値の型</summary>
    internal ITypeSymbol Underlying => Fields[0].Type;

    /// <summary>型引数を含む自身の型の名前</summary>
    internal string Self => PartialDeclaration.Name(Type);

    /// <summary>基底値一つの形の基底値の型の名前</summary>
    internal string UnderlyingName => Fields[0].TypeName;

    /// <summary>null を取りうる参照に付ける注釈
    /// C# 8 より前は空</summary>
    internal string Maybe => Annotations ? "?" : "";

    /// <summary>自身を引数に取るときの型の名前
    /// class での null の可能性</summary>
    internal string SelfOrNull => IsStruct ? Self : Self + Maybe;

    /// <summary>受け手の field を読む式</summary>
    /// <param name="receiver">値オブジェクトの式</param>
    /// <param name="field">読む field</param>
    /// <returns>struct では parse 済みかを確かめない field・class では property の読み出し</returns>
    internal string Raw(string receiver, ValueObjectField field) =>
        IsStruct ? $"{receiver}.{field.Storage}" : $"{receiver}.{field.Name}";

    /// <summary>生成した member に付ける属性の行</summary>
    internal static readonly string Generated = "    " + GeneratedCode.Attribute;

    /// <summary>型引数を省いた typeof に書く開いた型の名前</summary>
    /// <returns>global::Ns.Outer&lt;&gt;.Box&lt;,&gt; の形の名前</returns>
    internal string OpenName()
    {
        var chain = new List<INamedTypeSymbol>();
        for (var current = Type; current is not null; current = current.ContainingType)
            chain.Insert(0, current);

        var prefix = Type.ContainingNamespace.IsGlobalNamespace
            ? "global::"
            : Type.ContainingNamespace.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                + ".";
        return prefix
            + string.Join(
                ".",
                chain.Select(static part =>
                    PartialDeclaration.Escape(part.Name)
                    + (part.Arity == 0 ? "" : "<" + new string(',', part.Arity - 1) + ">")
                )
            );
    }

    /// <summary>利用者が引数なしの ToString を宣言したか</summary>
    internal bool DeclaresToString =>
        Type.GetMembers("ToString")
            .Any(static member =>
                member is IMethodSymbol { Parameters.IsEmpty: true, IsStatic: false }
            );
}
