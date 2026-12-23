using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.CodeFixes.Union;

namespace TypeModeling.Analyzers.Tests;

/// <summary>TYPMOD301 の報告の範囲と Case を複数の文書の partial の宣言に分けた型の書き換え</summary>
public sealed partial class UnionDeclarationMigrationFixTests
{
    private static readonly CSharpParseOptions Preview = new(LanguageVersion.Preview);

    private const string Cases = """
        namespace Probe;

        public sealed class Cat { }
        public sealed class Dog { }
        """;

    /// <summary>[Union] と Cat の Case を持つ Pet の最初の partial の宣言</summary>
    private const string SplitFirst = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat value);
        }
        """;

    /// <summary>別名で指す Dog の Case と member を持つ Pet の二つ目の partial の宣言</summary>
    private const string SplitSecond = """
        using Canine = Probe.Dog;

        namespace Probe;

        public partial struct Pet
        {
            partial void Case(Canine value);

            public string Name() => Value is Cat ? "cat" : "dog";
        }
        """;

    /// <summary>case 型の並びを置いた最初の partial の宣言の書き換えの結果</summary>
    private const string SplitFirstExpected = """
        using System.Runtime.CompilerServices;

        namespace Probe;

        public partial union Pet(Cat, Dog);
        """;

    /// <summary>Case を消して member を保った二つ目の partial の宣言の書き換えの結果</summary>
    private const string SplitSecondExpected = """
        using Canine = Probe.Dog;

        namespace Probe;

        public partial union Pet
        {
            public string Name() => Value is Cat ? "cat" : "dog";
        }
        """;

    /// <summary>別の文書の Case の型の case 型の並びを置く文書で指せる書き方での並び
    /// 他の文書の Case の削除と member の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Cases_split_across_documents_become_one_case_list_in_the_first_declaration()
    {
        using var workspace = new AdhocWorkspace();
        var (solution, ids) = Create(workspace.CurrentSolution, [Cases, SplitFirst, SplitSecond]);
        var reported = await Reported(solution);
        await Assert
            .That(
                reported.Select(diagnostic =>
                    diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)
                )
            )
            .IsEquivalentTo([
                "[Union] と Case で宣言した 'Pet' は、C# 15 の union 宣言 'union Pet(Cat, Dog)' に書き換えられる。",
            ]);

        var document = solution.GetDocument(reported[0].Location.SourceTree)!;
        var actions = new List<CodeAction>();
        await new MigrateUnionDeclarationFix().RegisterCodeFixesAsync(
            new CodeFixContext(
                document,
                reported[0],
                (action, _) => actions.Add(action),
                CancellationToken.None
            )
        );
        var operations = await actions.Single().GetOperationsAsync(CancellationToken.None);
        var migrated = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;

        var texts = await Task.WhenAll(
            ids.Select(async id => (await migrated.GetDocument(id)!.GetTextAsync()).ToString())
        );
        await Assert.That(texts[1]).IsEqualTo(SplitFirstExpected);
        await Assert.That(texts[2]).IsEqualTo(SplitSecondExpected);
        var compilation = await migrated.Projects.Single().GetCompilationAsync();
        await Assert
            .That(
                compilation!
                    .GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    .Select(error => error.ToString())
            )
            .IsEmpty();
        await Assert.That(await Reported(migrated)).IsEmpty();
    }

    /// <summary>値型の case を持つ型の不報告
    /// 理由: 生成の形が値型を boxing せずに持つこと</summary>
    /// <param name="caseType">値型の case の型</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("int")]
    [Arguments("int?")]
    [Arguments("System.DateTime")]
    public async Task Unions_with_a_value_type_case_are_not_reported(string caseType)
    {
        var source = $$"""
            using System.Runtime.CompilerServices;

            namespace Probe;

            [Union]
            public partial struct Pet
            {
                partial void Case(Cat value);
                partial void Case({{caseType}} value);
            }
            """;

        using var workspace = new AdhocWorkspace();
        var (solution, _) = Create(workspace.CurrentSolution, [Cases, source]);

        await Assert.That(await Reported(solution)).IsEmpty();
    }

    /// <summary>class 制約の無い型引数の case の不報告
    /// 理由: 値型になりうること
    /// class 制約の型引数の case の報告</summary>
    /// <param name="constraint">型引数の制約</param>
    /// <param name="reported">報告するか</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("", false)]
    [Arguments(" where T : struct", false)]
    [Arguments(" where T : class", true)]
    public async Task Type_parameter_cases_are_reported_only_when_constrained_to_reference_types(
        string constraint,
        bool reported
    )
    {
        var source = $$"""
            using System.Runtime.CompilerServices;

            namespace Probe;

            [Union]
            public partial struct Box<T>{{constraint}}
            {
                partial void Case(Cat value);
                partial void Case(T value);
            }
            """;

        using var workspace = new AdhocWorkspace();
        var (solution, _) = Create(workspace.CurrentSolution, [Cases, source]);

        await Assert.That((await Reported(solution)).Count).IsEqualTo(reported ? 1 : 0);
    }
}
