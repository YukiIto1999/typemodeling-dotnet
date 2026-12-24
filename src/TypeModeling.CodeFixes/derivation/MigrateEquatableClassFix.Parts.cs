using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;
using TypeModeling.Analyzers.Facts;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>書き換える前の構文木から決める record の宣言の部分</summary>
public sealed partial class MigrateEquatableClassFix
{
    /// <summary>書き換える前の構文木から決める record の宣言の部分</summary>
    /// <param name="target">書き換える宣言</param>
    /// <param name="compilation">型の compilation</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>消す member・外す属性・書き足す sealed と基底・位置引数・位置引数の説明</returns>
    private static EquatableRecordParts Parts(
        EquatableRecordTarget target,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        var declaration = target.Declaration;
        var model = compilation.GetSemanticModel(declaration.SyntaxTree);
        var equatable = compilation.GetTypeByMetadataName(
            ValueObjectContract.EquatableAttributeMetadataName
        );
        var properties = target
            .Properties.Select(property =>
                (PropertyDeclarationSyntax)
                    property.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken)
            )
            .ToArray();
        var constructor = target.Constructor;
        IEnumerable<MemberDeclarationSyntax> removed = constructor is null
            ? properties
            : [.. properties, constructor];
        return new EquatableRecordParts(
            [.. removed.Select(member => declaration.Members.IndexOf(member))],
            EquatableAttributes(declaration, model, equatable, cancellationToken),
            target.Type.IsSealed && !declaration.Modifiers.Any(SyntaxKind.SealedKeyword),
            AddedBase(target, model, cancellationToken),
            target.KeepPartial,
            constructor is null ? null : Positional(constructor.ParameterList, properties),
            constructor is null ? [] : Documentation(constructor, properties)
        );
    }

    /// <summary>generator が補っていた基底の閉じた class の書き方</summary>
    /// <param name="target">書き換える宣言</param>
    /// <param name="model">宣言の semantic model</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>宣言の位置での基底の短い書き方
    /// 基底が object か利用者が基底の class を書いたときの null</returns>
    private static string? AddedBase(
        EquatableRecordTarget target,
        SemanticModel model,
        CancellationToken cancellationToken
    ) =>
        target.Type.BaseType is { SpecialType: not SpecialType.System_Object } closed
        && target.Declaration.BaseList?.Types.Any(written =>
            model.GetTypeInfo(written.Type, cancellationToken).Type?.TypeKind == TypeKind.Class
        )
            is not true
            ? closed.ToMinimalDisplayString(model, target.Declaration.Identifier.SpanStart)
            : null;

    /// <summary>外す [Equatable] の属性の位置</summary>
    /// <param name="declaration">class の宣言</param>
    /// <param name="model">宣言の semantic model</param>
    /// <param name="equatable">[Equatable] の属性の型</param>
    /// <param name="cancellationToken">取消の token</param>
    /// <returns>[Equatable] の属性の並びの位置と並びの中の位置</returns>
    private static ImmutableArray<(int List, int Attribute)> EquatableAttributes(
        ClassDeclarationSyntax declaration,
        SemanticModel model,
        INamedTypeSymbol? equatable,
        CancellationToken cancellationToken
    ) =>
        declaration
            .AttributeLists.SelectMany(
                (list, index) =>
                    list.Attributes.Select(
                        (attribute, position) =>
                            (List: index, Attribute: position, Syntax: attribute)
                    )
            )
            .Where(found =>
                SymbolEqualityComparer.Default.Equals(
                    model
                        .GetSymbolInfo(found.Syntax, cancellationToken)
                        .Symbol?.ContainingType?.OriginalDefinition,
                    equatable
                )
            )
            .Select(found => (found.List, found.Attribute))
            .ToImmutableArray();

    /// <summary>型の文書化の comment に足す位置引数の名前と説明</summary>
    /// <param name="constructor">消すコンストラクタ</param>
    /// <param name="properties">引数を順に代入する property の宣言</param>
    /// <returns>property の summary かコンストラクタの引数の param の説明を持つ property の名前と説明</returns>
    private static ImmutableArray<(string Name, string Text)> Documentation(
        ConstructorDeclarationSyntax constructor,
        PropertyDeclarationSyntax[] properties
    ) =>
        properties
            .Select(
                (property, index) =>
                    (
                        Name: property.Identifier.ValueText,
                        Text: DocumentationText.Element(property, "summary", null)
                            ?? DocumentationText.Element(
                                constructor,
                                "param",
                                constructor.ParameterList.Parameters[index].Identifier.ValueText
                            )
                    )
            )
            .Where(entry => entry.Text is not null)
            .Select(entry => (entry.Name, entry.Text!))
            .ToImmutableArray();

    /// <summary>コンストラクタの引数の並びから作る位置引数の並び</summary>
    /// <param name="parameters">コンストラクタの引数の並び</param>
    /// <param name="properties">引数を順に代入する property の宣言</param>
    /// <returns>引数の区切りの書き方を保つ位置引数の並び</returns>
    private static ParameterListSyntax Positional(
        ParameterListSyntax parameters,
        PropertyDeclarationSyntax[] properties
    ) =>
        parameters
            .WithParameters(
                SeparatedList(
                    parameters.Parameters.Select(
                        (parameter, index) => Positional(parameter, properties[index])
                    ),
                    parameters.Parameters.GetSeparators()
                )
            )
            .WithoutTrivia();

    /// <summary>コンストラクタの引数と property から作る位置引数</summary>
    /// <param name="parameter">コンストラクタの引数</param>
    /// <param name="property">引数を代入する property</param>
    /// <returns>引数の属性・型・既定値と property の名前と property を対象にした property の属性を持つ位置引数</returns>
    private static ParameterSyntax Positional(
        ParameterSyntax parameter,
        PropertyDeclarationSyntax property
    )
    {
        var targeted = property.AttributeLists.Select(list =>
            (
                list.Target is null
                    ? list.WithTarget(
                        AttributeTargetSpecifier(
                            Identifier("property"),
                            Token(TriviaList(), SyntaxKind.ColonToken, TriviaList(Space))
                        )
                    )
                    : list
            )
                .WithoutTrivia()
                .WithTrailingTrivia(Space)
        );
        return parameter
            .WithAttributeLists(parameter.AttributeLists.AddRange(targeted))
            .WithIdentifier(
                Identifier(
                    parameter.Identifier.LeadingTrivia,
                    property.Identifier.Text,
                    parameter.Identifier.TrailingTrivia
                )
            );
    }
}
