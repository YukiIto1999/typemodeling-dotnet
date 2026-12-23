using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.Analyzers.Facts;

namespace TypeModeling.CodeFixes.Derivation;

/// <summary>字下げの深さと本文の一行</summary>
/// <param name="Depth">member の字下げからの深さ</param>
/// <param name="Text">字下げを除いた本文</param>
internal sealed record SequenceEqualityLine(int Depth, string Text);

/// <summary>列の member を要素で比べる Equals と GetHashCode の本文</summary>
/// <remarks>
/// 比べる member は record が合成する等価と同じく、型の全ての instance の field で、自動実装の property は property の名前で読む。
/// 参照で比べる member が全て、要素を値で比べる 1 次元の配列か、IList&lt;T&gt; か IReadOnlyList&lt;T&gt; を実装する class のときだけ書く。
/// 他の class は構造が分からず、書いた Equals はそれを参照で比べたまま診断だけを消すので書かない。
/// 利用者が GetHashCode を書いた型も、その hash が書く Equals と合うかを確かめられないので書かない。
/// instance の field が <see cref="MemberBudget"/> を超える型も、書く本文の大きさと調べる field の数を抑えるために書かない。
/// 列は同じ参照か、どちらも null でなく要素が順に等しいときに等しく、hash は要素の hash を順に畳み込む。他の member は EqualityComparer&lt;T&gt;.Default で比べる
/// </remarks>
internal sealed class SequenceEquality
{
    private const string Comparer = "global::System.Collections.Generic.EqualityComparer";

    /// <summary>比べる member の数の上限</summary>
    internal const int MemberBudget = 256;

    private readonly INamedTypeSymbol _type;
    private readonly IReadOnlyList<Member> _members;
    private readonly SymbolDisplayFormat _format;
    private readonly bool _annotations;
    private readonly bool _notPattern;

    private SequenceEquality(INamedTypeSymbol type, IReadOnlyList<Member> members, bool annotations, bool notPattern)
    {
        _type = type;
        _members = members;
        _annotations = annotations;
        _notPattern = notPattern;
        _format = annotations
            ? SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier)
            : SymbolDisplayFormat.FullyQualifiedFormat;
    }

    /// <summary>型に書く等価の本文</summary>
    /// <param name="type">TYPMOD031 の record か TYPMOD057 の [Equatable] の型</param>
    /// <param name="model">書く宣言の文書の semantic model</param>
    /// <param name="position">書く宣言の位置。nullable の注釈と言語の版を決める</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>本文。参照で比べる member に列でないものがあるか、利用者が GetHashCode を書いたか、member が上限を超えるなら null</returns>
    internal static SequenceEquality? Of(INamedTypeSymbol type, SemanticModel model, int position, CancellationToken cancellationToken)
    {
        if (type.GetMembers("GetHashCode").Any(IsWrittenByUser))
            return null;

        var members = new List<Member>();
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>().Where(field => !field.IsStatic && !field.IsConst))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (members.Count == MemberBudget)
                return null;
            ITypeSymbol? element = null;
            if (ReferenceEquality.ComparesByReference(field.Type))
            {
                element = ElementOf(field.Type);
                if (element is null || ReferenceEquality.ComparesByReference(element))
                    return null;
            }

            members.Add(new Member(ReadName(field), field.Type, element));
        }

        if (!members.Any(member => member.Element is not null))
            return null;

        var annotations = model.GetNullableContext(position).AnnotationsEnabled();
        var notPattern = ((CSharpParseOptions)model.SyntaxTree.Options).LanguageVersion >= LanguageVersion.CSharp9;
        return new SequenceEquality(type, members, annotations, notPattern);
    }

    /// <summary>Equals の行</summary>
    /// <returns>record は合成の規則に合う修飾子、他の型は IEquatable&lt;T&gt; の実装の宣言</returns>
    internal IReadOnlyList<SequenceEqualityLine> EqualsMethod()
    {
        var reference = _type.IsReferenceType;
        var modifier = reference && _type.IsRecord && !_type.IsSealed ? "virtual " : "";
        var operand = Display(_type) + (reference && _annotations ? "?" : "");
        var conditions = new List<string>();
        if (reference)
            conditions.Add(NotNull("other"));
        if (reference && _type.IsRecord)
        {
            if (_type.BaseType is { IsRecord: true } parent)
                conditions.Add($"base.Equals(({Display(parent)})other)");
            else if (!_type.IsSealed)
                conditions.Add("this.EqualityContract == other.EqualityContract");
        }

        conditions.AddRange(_members.Select(MemberEquality));
        var lines = new List<SequenceEqualityLine> { new(0, $"public {modifier}bool Equals({operand} other) =>") };
        lines.AddRange(conditions.Select((condition, index) => new SequenceEqualityLine(
            1,
            (index == 0 ? "" : "&& ") + condition + (index == conditions.Count - 1 ? ";" : ""))));
        return lines;
    }

    /// <summary>GetHashCode の行</summary>
    /// <returns>Equals が比べる member の hash を順に畳み込む宣言</returns>
    internal IReadOnlyList<SequenceEqualityLine> HashCodeMethod()
    {
        var lines = new List<SequenceEqualityLine>
        {
            new(0, "public override int GetHashCode()"),
            new(0, "{"),
            new(1, $"var hash = {HashSeed()};"),
        };
        foreach (var member in _members)
        {
            var self = "this." + member.Name;
            if (member.Element is null)
            {
                lines.Add(new(1, Combine(self, member.Type)));
                continue;
            }

            lines.Add(new(1, $"if ({NotNull(self)})"));
            lines.Add(new(1, "{"));
            lines.Add(new(2, $"foreach (var item in {self})"));
            lines.Add(new(2, "{"));
            lines.Add(new(3, Combine("item", member.Element)));
            lines.Add(new(2, "}"));
            lines.Add(new(1, "}"));
        }

        lines.Add(new(1, "return hash;"));
        lines.Add(new(0, "}"));
        return lines;
    }

    /// <summary>一つの member の等価の条件</summary>
    private string MemberEquality(Member member)
    {
        var (self, other) = ("this." + member.Name, "other." + member.Name);
        return member.Element is null
            ? $"{Comparer}<{Display(member.Type)}>.Default.Equals({self}, {other})"
            : $"(global::System.Object.ReferenceEquals({self}, {other}) || {NotNull(self)} && {NotNull(other)} && global::System.Linq.Enumerable.SequenceEqual({self}, {other}))";
    }

    /// <summary>hash の初期値。基底の record の状態と、sealed でない record の型を含める</summary>
    private string HashSeed() =>
        (_type.IsReferenceType && _type.IsRecord, _type.BaseType) switch
        {
            (true, { IsRecord: true }) => "base.GetHashCode()",
            (true, _) when !_type.IsSealed => "this.EqualityContract.GetHashCode()",
            _ => "17",
        };

    /// <summary>一つの値の hash を畳み込む文。null の値は 0</summary>
    private static string Combine(string value, ITypeSymbol type)
    {
        var hash = type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
            ? $"{value}.GetHashCode()"
            : $"({value} is null ? 0 : {value}.GetHashCode())";
        return $"hash = unchecked(hash * 31 + {hash});";
    }

    private string NotNull(string value) => _notPattern ? $"{value} is not null" : $"!({value} is null)";

    private string Display(ITypeSymbol type) => type.ToDisplayString(_format);

    /// <summary>順に並ぶ要素の型</summary>
    /// <param name="type">参照で比べる member の型</param>
    /// <returns>1 次元の配列か、IList&lt;T&gt; か IReadOnlyList&lt;T&gt; を一つの要素の型で実装する型の要素の型。他は null</returns>
    private static ITypeSymbol? ElementOf(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
            return array.IsSZArray ? array.ElementType : null;

        var elements = type.AllInterfaces
            .Where(contract => contract is { Name: "IList" or "IReadOnlyList", Arity: 1 } && contract.ContainingNamespace.ToDisplayString() == "System.Collections.Generic")
            .Select(contract => contract.TypeArguments[0])
            .Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)
            .ToArray();
        return elements.Length == 1 ? elements[0] : null;
    }

    /// <summary>利用者が書いた member かの判定。compiler の合成と generator の生成を除く</summary>
    private static bool IsWrittenByUser(ISymbol member) =>
        !member.IsImplicitlyDeclared
        && !member.GetAttributes().Any(data => data.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute");

    /// <summary>field を読む名前。自動実装の property と field 風の event は宣言の名前</summary>
    private static string ReadName(IFieldSymbol field)
    {
        var name = (field.AssociatedSymbol ?? field).Name;
        return SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
    }

    /// <summary>比べる member</summary>
    /// <param name="Name">型の中で読む名前</param>
    /// <param name="Type">member の型</param>
    /// <param name="Element">列なら要素の型、他は null</param>
    private sealed record Member(string Name, ITypeSymbol Type, ITypeSymbol? Element);
}
