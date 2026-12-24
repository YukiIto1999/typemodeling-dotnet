using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TypeModeling.CodeFixes.Union;

/// <summary>書き換え先の宣言への属性の付けられ方の判定</summary>
public sealed partial class MigrateUnionPartialConstructorFormFix
{
    /// <summary>宣言の属性を全て書き換え先の宣言に付けられるかの判定</summary>
    /// <param name="member">コンストラクタか partial void Case の宣言</param>
    /// <param name="target">書き換え先の宣言の属性の対象</param>
    /// <param name="compilation">宣言の project の compilation</param>
    /// <param name="cancellationToken">取り消しの token</param>
    /// <returns>対象の指定(<c>return:</c> など)が無く全ての属性を対象に付けられるなら true</returns>
    private static bool AttributesApply(
        MemberDeclarationSyntax member,
        System.AttributeTargets target,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        if (member.AttributeLists.Count == 0)
            return true;

        var model = compilation.GetSemanticModel(member.SyntaxTree);
        return member.AttributeLists.All(list => list.Target is null)
            && member
                .AttributeLists.SelectMany(list => list.Attributes)
                .All(attribute =>
                    AppliesTo(
                        model.GetSymbolInfo(attribute, cancellationToken).Symbol?.ContainingType,
                        target
                    )
                );
    }

    /// <summary>属性を対象に付けられるかの判定</summary>
    /// <param name="attribute">属性の型
    /// 解決できないときの null</param>
    /// <param name="target">属性の対象</param>
    /// <returns>AttributeUsage の対象(無ければ基底の型のもの・どれにも無ければ全て)が対象を含むときの true</returns>
    private static bool AppliesTo(INamedTypeSymbol? attribute, System.AttributeTargets target)
    {
        if (attribute is null)
            return false;

        for (var type = attribute; type is not null; type = type.BaseType)
        {
            var usage = type.GetAttributes()
                .FirstOrDefault(data =>
                    data.AttributeClass
                        is {
                            Name: nameof(System.AttributeUsageAttribute),
                            ContainingNamespace:
                            { Name: nameof(System), ContainingNamespace.IsGlobalNamespace: true }
                        }
                );
            if (
                usage is { ConstructorArguments.Length: > 0 }
                && usage.ConstructorArguments[0].Value is int targets
            )
                return ((System.AttributeTargets)targets & target) != 0;
        }

        return true;
    }
}
