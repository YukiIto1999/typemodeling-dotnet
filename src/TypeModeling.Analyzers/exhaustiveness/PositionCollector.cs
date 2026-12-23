using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>switch の arm の pattern が型を調べる部分値の位置の収集</summary>
public static class PositionCollector
{
    /// <summary>switch 式か switch 文の入力と全ての arm か case のラベルの pattern から集めた位置</summary>
    /// <param name="operation">位置を集める switch 式か switch 文</param>
    /// <returns>pattern が型を調べる部分値の位置
    /// 重複の足す pattern の段階での除去
    /// switch でなければ空
    /// 入れ子が NestingLimit.Depth を超えるか部分 pattern の数が PatternBudget.Elements を超えれば null</returns>
    /// <remarks>
    /// 閉じた型の値を絞る部分 pattern での絞った後の型の位置からの除外
    /// 理由: その位置の型を入力の型に持つ部分 pattern
    /// not の内側だけに現れる位置への存在しない値の追加の網羅の判定への無影響
    /// 理由: 他の arm が調べない位置
    /// 定数の case のラベルでの入力だけの位置
    /// 理由: 型を調べないラベル
    /// null の switch は位置の一覧が一部だけなので呼び出し側での網羅の判定の対象外
    /// </remarks>
    internal static ImmutableArray<PatternPosition>? Collect(IOperation? operation) =>
        operation switch
        {
            ISwitchExpressionOperation switchExpression => Collect(
                switchExpression.Value,
                switchExpression.Arms.Select(arm => arm.Pattern)
            ),
            ISwitchOperation switchStatement => Collect(
                switchStatement.Value,
                switchStatement
                    .Cases.SelectMany(section => section.Clauses)
                    .OfType<IPatternCaseClauseOperation>()
                    .Select(clause => clause.Pattern)
            ),
            _ => [],
        };

    /// <summary>switch の入力と arm の pattern から集めた位置</summary>
    /// <param name="value">switch の入力の式</param>
    /// <param name="patterns">全ての arm か case のラベルの pattern</param>
    /// <returns>pattern が型を調べる部分値の位置
    /// 入れ子が NestingLimit.Depth を超えるか全ての pattern の部分 pattern の数が PatternBudget.Elements を超えれば null</returns>
    private static ImmutableArray<PatternPosition>? Collect(
        IOperation value,
        IEnumerable<IPatternOperation> patterns
    )
    {
        var unionMatching = CSharp15.HasUnions(value.Syntax.SyntaxTree);
        var positions = new List<PatternPosition>
        {
            At(PatternPath.Root, value.Type, value, unionMatching),
        };
        if (!AddTupleElements(positions, value, PatternPath.Root, unionMatching, 0))
            return null;

        var budget = new PatternBudget();
        foreach (var pattern in patterns)
        {
            var complete = PatternWalk.Run(
                pattern,
                PatternPath.Root,
                intoOpaque: false,
                visit =>
                    positions.Add(At(visit.Path, visit.Pattern.InputType, null, unionMatching)),
                budget
            );
            if (!complete)
                return null;
        }

        return [.. positions];
    }

    /// <summary>組の式の入力の各要素と入れ子の組の要素の位置の追加</summary>
    /// <param name="positions">位置を足す一覧</param>
    /// <param name="value">位置の式</param>
    /// <param name="path">入力から位置の式への経路</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <param name="depth">入力の組からの入れ子の深さ</param>
    /// <returns>全ての要素を足したら true で組の入れ子が NestingLimit.Depth を超えたら false</returns>
    /// <remarks>入れ子の組の中の union の Value の参照も位置
    /// 理由: 式のまま残る組の式の要素</remarks>
    private static bool AddTupleElements(
        List<PatternPosition> positions,
        IOperation value,
        PatternPath path,
        bool unionMatching,
        int depth
    )
    {
        if (value is not ITupleOperation tuple)
            return true;

        if (depth > NestingLimit.Depth)
            return false;

        for (var index = 0; index < tuple.Elements.Length; index++)
        {
            var element = tuple.Elements[index];
            var elementPath = path.Element(null, index, tuple.Elements.Length);
            positions.Add(At(elementPath, element.Type, element, unionMatching));
            if (!AddTupleElements(positions, element, elementPath, unionMatching, depth + 1))
                return false;
        }

        return true;
    }

    /// <summary>部分値の位置とその位置の値が属する union 型</summary>
    /// <param name="path">入力から部分値への経路</param>
    /// <param name="type">その位置で pattern が受け取る型
    /// 型のない式なら null</param>
    /// <param name="operation">その位置の式
    /// 式が分からなければ null</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <returns>union 型の Value の参照か言語が Value に pattern を当てる union 型の位置のときのその union 型を持つ位置</returns>
    private static PatternPosition At(
        PatternPath path,
        ITypeSymbol? type,
        IOperation? operation,
        bool unionMatching
    )
    {
        if (UnionOfValue(operation) is { } valueUnion)
            return new(path, type, valueUnion);

        return MatchedUnion(type, unionMatching) is { } matchedUnion
            ? new(path, type, matchedUnion, MatchesUnion: true)
            : new(path, type);
    }

    /// <summary>C# 15 の union の照合での位置に当てた pattern が Value に当たる union 型</summary>
    /// <param name="type">位置の型
    /// 型のない式なら null</param>
    /// <param name="unionMatching">言語が union 型の値への pattern を Value に当てるなら true</param>
    /// <returns>言語が union の照合を持ち位置の型が union 型のときのその union 型
    /// それ以外は null</returns>
    public static INamedTypeSymbol? MatchedUnion(ITypeSymbol? type, bool unionMatching) =>
        unionMatching && type is INamedTypeSymbol named && UnionTypeSet.IsUnion(named)
            ? named
            : null;

    /// <summary>閉じた型の値か union の値を照合する switch 文かの判定</summary>
    /// <param name="operation">判定する operation</param>
    /// <returns>switch 文の入力が union の Value の参照・言語が照合する union 型・閉じた型・閉じた class に制約された型引数のいずれかなら true</returns>
    internal static bool IsClosedStatement(IOperation? operation) =>
        operation is ISwitchOperation { Value: var value }
        && (
            UnionOfValue(value) is not null
            || MatchedUnion(value.Type, CSharp15.HasUnions(value.Syntax.SyntaxTree)) is not null
            || ClosedTypeSet.EffectiveClosedType(value.Type) is not null
        );

    /// <summary>union 型の Value を参照する operation の union 型</summary>
    /// <param name="operation">参照を調べる operation
    /// 式が分からなければ null</param>
    /// <returns>
    /// union 型かその union member provider の Value の参照か Value で初期化して以後書き込まないローカルの参照のときのその union 型
    /// それ以外は null
    /// </returns>
    public static INamedTypeSymbol? UnionOfValue(IOperation? operation)
    {
        if (operation is ILocalReferenceOperation)
        {
            var followed = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
            while (operation is ILocalReferenceOperation reference && followed.Add(reference.Local))
                operation = UnchangedInitializer(reference);
        }

        return operation is IPropertyReferenceOperation property
            ? UnionOfValueProperty(property)
            : null;
    }

    /// <summary>union 型の Value の property の参照の union 型</summary>
    /// <param name="reference">property の参照</param>
    /// <returns>union 型かその union member provider の Value の参照のときのその union 型
    /// それ以外は null</returns>
    private static INamedTypeSymbol? UnionOfValueProperty(IPropertyReferenceOperation reference)
    {
        if (reference.Property is not { ContainingType: { } owner } property)
            return null;

        var union = UnionTypeSet.IsUnion(owner) ? owner : owner.ContainingType;
        return
            UnionTypeSet.IsUnion(union)
            && SymbolEqualityComparer.Default.Equals(UnionTypeSet.ValueProperty(union), property)
            ? union
            : null;
    }

    /// <summary>宣言の初期化子の値を保つローカルのその初期化子</summary>
    /// <param name="reference">ローカルの参照</param>
    /// <returns>
    /// ref でないローカルが宣言で初期化され有効範囲のどこでも書き込み・ref の取得・address の取得を受けないときの初期化子の operation
    /// それ以外は null
    /// </returns>
    /// <remarks>readonly のローカル相当のための初期化子の値と同じ参照の値</remarks>
    private static IOperation? UnchangedInitializer(ILocalReferenceOperation reference)
    {
        var local = reference.Local;
        if (
            local.RefKind != RefKind.None
            || reference.SemanticModel is not { } model
            || local.DeclaringSyntaxReferences is not { Length: 1 } declarations
            || declarations[0] is not { } declaration
            || declaration.SyntaxTree != model.SyntaxTree
            || declaration.GetSyntax()
                is not VariableDeclaratorSyntax { Initializer.Value: { } initializer } declarator
            || declaration.Span.Start >= reference.Syntax.SpanStart
            || LocalScope(declarator) is not { } scope
        )
            return null;

        var written = scope
            .DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Any(name =>
                name.Identifier.ValueText == local.Name
                && IsWritten(name)
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, local)
            );
        return written ? null : model.GetOperation(initializer);
    }

    /// <summary>宣言したローカルの有効範囲の構文</summary>
    /// <param name="declarator">ローカルの宣言子</param>
    /// <returns>ローカルの宣言文を含む block・switch 文・compilation unit か宣言を持つ for・using・fixed の文
    /// それ以外は null</returns>
    private static SyntaxNode? LocalScope(VariableDeclaratorSyntax declarator) =>
        declarator.Parent?.Parent switch
        {
            LocalDeclarationStatementSyntax statement => statement
                .Ancestors()
                .FirstOrDefault(ancestor =>
                    ancestor is BlockSyntax or SwitchStatementSyntax or CompilationUnitSyntax
                ),
            ForStatementSyntax or UsingStatementSyntax or FixedStatementSyntax => declarator
                .Parent
                .Parent,
            _ => null,
        };

    /// <summary>名前の参照が書き込みか ref か address の取得かの判定</summary>
    /// <param name="name">ローカルの名前の参照</param>
    /// <returns>代入の左辺・増減・ref か out の引数・ref の式・address の取得・分解の代入の左辺の要素なら true</returns>
    private static bool IsWritten(ExpressionSyntax name)
    {
        var node = name;
        while (
            node.Parent
                is ParenthesizedExpressionSyntax
                    or PostfixUnaryExpressionSyntax
                    {
                        RawKind: (int)SyntaxKind.SuppressNullableWarningExpression
                    }
        )
            node = (ExpressionSyntax)node.Parent;

        return node.Parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == node,
            PrefixUnaryExpressionSyntax prefix => prefix.Kind()
                is SyntaxKind.PreIncrementExpression
                    or SyntaxKind.PreDecrementExpression
                    or SyntaxKind.AddressOfExpression,
            PostfixUnaryExpressionSyntax postfix => postfix.Kind()
                is SyntaxKind.PostIncrementExpression
                    or SyntaxKind.PostDecrementExpression,
            RefExpressionSyntax => true,
            ArgumentSyntax argument => argument.RefKindKeyword.Kind()
                is SyntaxKind.RefKeyword
                    or SyntaxKind.OutKeyword
                || argument.Parent is TupleExpressionSyntax tuple && IsWritten(tuple),
            _ => false,
        };
    }
}
