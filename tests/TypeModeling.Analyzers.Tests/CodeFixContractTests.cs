using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.CodeFixes.Union;
using TypeModeling.Specification;

namespace TypeModeling.Analyzers.Tests;

/// <summary>仕様の catalog の code fix と TypeModeling.CodeFixes の provider の一致</summary>
/// <remarks>
/// key は「codefix:{code fix の ID}」
/// ID「TypeModeling.X」の code fix の受け持ちは provider の class「XFix」
/// 未実装の code fix の載せ先は保留の台帳(verification/pending/codefix.tsv)
/// 題と equivalence key の照合は corpus の移行の検査
/// </remarks>
public sealed class CodeFixContractTests
{
    private const string Scope = "codefix:";

    private const string IdPrefix = "TypeModeling.";

    private const string ClassSuffix = "Fix";

    /// <summary>catalog の全ての code fix ごとのその診断を直す一つの provider
    /// 全ての provider の catalog での存在</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Every_code_fix_agrees_across_catalog_and_providers()
    {
        var specified = Catalog.Current.CodeFixes.ToDictionary(
            entry => entry.Value.Id,
            entry => entry.Value,
            StringComparer.Ordinal
        );
        var providers = typeof(MigrateUnionPartialConstructorFormFix)
            .Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(CodeFixProvider).IsAssignableFrom(type))
            .ToDictionary(
                type =>
                    IdPrefix
                    + (
                        type.Name.EndsWith(ClassSuffix, StringComparison.Ordinal)
                            ? type.Name[..^ClassSuffix.Length]
                            : type.Name
                    ),
                StringComparer.Ordinal
            );
        var ids = specified.Keys.Concat(providers.Keys).Distinct(StringComparer.Ordinal).ToArray();
        var failures = ids.Select(id =>
                (
                    Id: id,
                    Problems: Problems(
                        specified.GetValueOrDefault(id),
                        providers.GetValueOrDefault(id)
                    )
                )
            )
            .Where(result => result.Problems.Count > 0)
            .ToDictionary(
                result => Scope + result.Id,
                result => string.Join("; ", result.Problems),
                StringComparer.Ordinal
            );

        var mismatches = Pending.Reconcile(
            Scope,
            new CheckOutcome([.. ids.Select(id => Scope + id)], failures)
        );

        await Assert.That(string.Join("\n", mismatches)).IsEmpty();
    }

    private static List<string> Problems(CodeFixSpec? fix, Type? provider)
    {
        if (fix is null)
        {
            return [$"provider {provider!.Name} が catalog に無い"];
        }

        if (provider is null)
        {
            return [$"provider の class {fix.Id[IdPrefix.Length..]}{ClassSuffix} が無い"];
        }

        var problems = new List<string>();
        if (!provider.Name.EndsWith(ClassSuffix, StringComparison.Ordinal))
        {
            problems.Add($"class の名前 {provider.Name} が {ClassSuffix} で終わらない");
        }

        if (
            provider.GetCustomAttribute<ExportCodeFixProviderAttribute>() is not { } export
            || !export.Languages.SequenceEqual([LanguageNames.CSharp])
        )
        {
            problems.Add("C# の ExportCodeFixProvider が無い");
        }

        var fixable = (
            (CodeFixProvider)Activator.CreateInstance(provider)!
        ).FixableDiagnosticIds.Order(StringComparer.Ordinal);
        var expected = fix.Fixes.Select(diagnostic => diagnostic.Id).Order(StringComparer.Ordinal);
        if (!fixable.SequenceEqual(expected, StringComparer.Ordinal))
        {
            problems.Add(
                $"直す診断が [{string.Join(", ", fixable)}]。仕様は [{string.Join(", ", expected)}]"
            );
        }

        return problems;
    }
}
