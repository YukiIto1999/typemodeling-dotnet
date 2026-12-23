using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeModeling.Analyzers.Diagnostics.Migration;

namespace TypeModeling.CodeFixes.Union;

/// <summary><see cref="UnionCustomForm"/> が case の宣言の代わりに置く member</summary>
internal static class UnionCustomMembers
{
    /// <summary>case の宣言の書き換えの member</summary>
    /// <param name="member">partial コンストラクタか partial void Case の宣言</param>
    /// <param name="declaration">宣言を持つ型の宣言</param>
    /// <param name="type">union 型</param>
    /// <param name="model">宣言の文書の semantic model</param>
    /// <param name="conversions">case 型からの暗黙の変換を書くか(C# 15 より前の版)</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>Value に代入するコンストラクタと書けるときの case 型からの暗黙の変換</returns>
    internal static IEnumerable<MemberDeclarationSyntax> CaseMembers(
        MemberDeclarationSyntax member,
        TypeDeclarationSyntax declaration,
        INamedTypeSymbol type,
        SemanticModel model,
        bool conversions,
        CancellationToken cancellationToken)
    {
        var parameters = member is ConstructorDeclarationSyntax constructor ? constructor.ParameterList : ((MethodDeclarationSyntax)member).ParameterList;
        var parameter = parameters.Parameters[0];
        var body = SyntaxFactory.ArrowExpressionClause(
            SyntaxFactory.Token(SyntaxKind.EqualsGreaterThanToken).WithTrailingTrivia(SyntaxFactory.Space),
            SyntaxFactory.ParseExpression($"this.Value = {parameter.Identifier.Text}"));
        var written = member as ConstructorDeclarationSyntax ?? FromCaseMethod((MethodDeclarationSyntax)member, declaration);
        yield return written
            .WithModifiers(WithoutPartial(written.Modifiers))
            .WithParameterList(parameters.WithTrailingTrivia(SyntaxFactory.Space))
            .WithExpressionBody(body);

        if (!conversions || model.GetTypeInfo(parameter.Type!, cancellationToken).Type is not { } caseType || !AllowsConversion(type, caseType))
            yield break;

        var union = UnionTypeName(declaration);
        yield return Added(member, $"public static implicit operator {union}({parameter.Type!.WithoutTrivia()} value) => new {union}(value);");
    }

    /// <summary>partial void Case の宣言と同じ属性と trivia の公開のコンストラクタ</summary>
    /// <param name="method">partial void Case の宣言</param>
    /// <param name="declaration">union 型の宣言</param>
    /// <returns>partial を public に置き換えたコンストラクタ
    /// 生成の形と同じ公開のコンストラクタ</returns>
    private static ConstructorDeclarationSyntax FromCaseMethod(MethodDeclarationSyntax method, TypeDeclarationSyntax declaration)
    {
        var partial = method.Modifiers[method.Modifiers.IndexOf(SyntaxKind.PartialKeyword)];
        var modifiers = method.Modifiers.Replace(partial, SyntaxFactory.Token(partial.LeadingTrivia, SyntaxKind.PublicKeyword, partial.TrailingTrivia));
        return SyntaxFactory.ConstructorDeclaration(
            method.AttributeLists,
            modifiers,
            declaration.Identifier.WithoutTrivia(),
            method.ParameterList,
            initializer: null,
            body: null,
            expressionBody: null,
            method.SemicolonToken);
    }

    /// <summary>case の宣言の後に足す member</summary>
    /// <param name="constructor">前に置く case の宣言</param>
    /// <param name="text">member の本文</param>
    /// <returns>宣言と同じ字下げで空行を挟んで置く member</returns>
    private static MemberDeclarationSyntax Added(MemberDeclarationSyntax constructor, string text)
    {
        var endOfLine = constructor.GetTrailingTrivia().LastOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));
        var newLine = endOfLine.IsKind(SyntaxKind.EndOfLineTrivia) ? endOfLine : SyntaxFactory.CarriageReturnLineFeed;
        var indentation = constructor.GetLeadingTrivia().LastOrDefault(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia));
        var leading = indentation.IsKind(SyntaxKind.WhitespaceTrivia) ? SyntaxFactory.TriviaList(newLine, indentation) : SyntaxFactory.TriviaList(newLine);
        return SyntaxFactory.ParseMemberDeclaration(text)!.WithLeadingTrivia(leading).WithTrailingTrivia(newLine);
    }

    /// <summary>partial を外した修飾子</summary>
    /// <param name="modifiers">partial コンストラクタの修飾子</param>
    /// <returns>partial の前の trivia を次の修飾子に移した修飾子</returns>
    private static SyntaxTokenList WithoutPartial(SyntaxTokenList modifiers)
    {
        var index = modifiers.IndexOf(SyntaxKind.PartialKeyword);
        if (index < 0)
            return modifiers;

        var leading = modifiers[index].LeadingTrivia;
        var removed = modifiers.RemoveAt(index);
        return index < removed.Count ? removed.Replace(removed[index], removed[index].WithLeadingTrivia(leading.AddRange(removed[index].LeadingTrivia))) : removed;
    }

    /// <summary>型の宣言に書く union 型の名前</summary>
    /// <param name="declaration">union 型の宣言</param>
    /// <returns>型引数の並びを含む名前</returns>
    private static string UnionTypeName(TypeDeclarationSyntax declaration) =>
        declaration.Identifier.Text + (declaration.TypeParameterList is { } parameters
            ? "<" + string.Join(", ", parameters.Parameters.Select(parameter => parameter.Identifier.Text)) + ">"
            : "");

    /// <summary>case 型からの暗黙の変換を宣言できるかの判定</summary>
    /// <param name="union">union 型</param>
    /// <param name="caseType">case 型</param>
    /// <returns>言語が利用者定義の変換を許して利用者がまだ宣言していない case 型のときの true
    /// 生成の形と同じ規則
    /// partial void Case から generator が足した変換の利用者の宣言からの除外</returns>
    private static bool AllowsConversion(INamedTypeSymbol union, ITypeSymbol caseType) =>
        caseType.TypeKind != TypeKind.Interface &&
        caseType.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType) &&
        !SymbolEqualityComparer.Default.Equals(caseType, union) &&
        !union.GetMembers(WellKnownMemberNames.ImplicitConversionName)
            .OfType<IMethodSymbol>()
            .Any(conversion => SymbolEqualityComparer.Default.Equals(conversion.Parameters[0].Type, caseType) && conversion.DeclaringSyntaxReferences.Any(IsWritten));

    /// <summary>利用者が書いた宣言かの判定</summary>
    /// <param name="reference">宣言の位置</param>
    /// <returns>union の生成 source の外の宣言のときの true</returns>
    private static bool IsWritten(SyntaxReference reference) =>
        !UnionPartialConstructorFormAnalyzer.IsGeneratedUnionSource(reference.SyntaxTree);

    /// <summary>union 型の Value</summary>
    /// <param name="constructor">前に置く case の宣言</param>
    /// <param name="type">union 型</param>
    /// <param name="model">宣言の文書の semantic model</param>
    /// <returns>null を取りうる case 型があり nullable の注釈が有効なときの object? か他の object の get だけの自動 property</returns>
    internal static MemberDeclarationSyntax ValueProperty(MemberDeclarationSyntax constructor, INamedTypeSymbol type, SemanticModel model)
    {
        var nullable = model.GetNullableContext(constructor.SpanStart).AnnotationsEnabled() &&
            UnionPartialConstructorFormAnalyzer.CaseConstructors(type)
                .Concat(UnionPartialConstructorFormAnalyzer.CaseMethods(type))
                .Any(candidate => CanBeNull(candidate.Parameters[0].Type));
        return Added(constructor, $"public {(nullable ? "object?" : "object")} Value {{ get; }}");
    }

    /// <summary>case 型の値が null になりうるかの判定</summary>
    /// <param name="type">case 型</param>
    /// <returns>null を取りうるときの true
    /// 生成の形の Value の型と同じ規則</returns>
    private static bool CanBeNull(ITypeSymbol type) => type switch
    {
        { IsValueType: true } => type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T,
        ITypeParameterSymbol parameter => !parameter.HasNotNullConstraint,
        _ => type.NullableAnnotation != NullableAnnotation.NotAnnotated,
    };
}
