using ArchUnitNET.Fluent;
using ArchUnitNET.TUnit;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using TypeModeling.Testing.Closure;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace TypeModeling.Architecture.Tests;

/// <summary>layer の参照の向きと公開の範囲と副作用の参照の禁止の検査</summary>
/// <remarks>失敗の出力は ArchUnitNET の違反の型と参照先の全て</remarks>
public sealed class LayerRuleTests
{
    /// <summary>src と specification の全ての project の layer の宣言</summary>
    /// <remarks>新しい project の宣言を足すまでの失敗</remarks>
    /// <returns>確認の完了</returns>
    [Test]
    public async Task Every_layer_project_declares_the_references_it_may_make()
    {
        var projects = (
            await SolutionClosureConformance.RepoProjectPathsAsync(
                Layers.RepoRoot(),
                CancellationToken.None
            )
        )
            .Where(path =>
                path.StartsWith("src/", StringComparison.Ordinal)
                || path.StartsWith("specification/", StringComparison.Ordinal)
            )
            .ToHashSet(StringComparer.Ordinal);
        var declared = Layers
            .All.Select(layer => layer.ProjectPath)
            .ToHashSet(StringComparer.Ordinal);
        var violations = projects
            .Except(declared, StringComparer.Ordinal)
            .Select(path => $"{path}: 参照してよい assembly の宣言が無い")
            .Concat(
                declared
                    .Except(projects, StringComparer.Ordinal)
                    .Select(path => $"{path}: 宣言した project が repository に無い")
            )
            .Order(StringComparer.Ordinal);

        await Assert.That(string.Join("\n", violations)).IsEmpty();
    }

    /// <summary>layer の型の宣言した repository の assembly の型だけへの依存</summary>
    [Test]
    public void Layer_types_depend_only_on_the_repository_assemblies_their_layer_declares()
    {
        Layers
            .All.Select(DeclaredReferencesOnly)
            .Aggregate((left, right) => left.And(right))
            .Check(Layers.Architecture);
    }

    /// <summary>Testing.Host の型の非公開</summary>
    /// <remarks>環境変数の読み取りを許す型の TypeModeling.Testing の外への非公開</remarks>
    [Test]
    public void Testing_host_types_are_not_public()
    {
        Types()
            .That()
            .ResideInAssembly(Layers.Named("TypeModeling.Testing.Host").Assembly)
            .Should()
            .NotBePublic()
            .Because("Testing.Host の利用者は InternalsVisibleTo の TypeModeling.Testing だけ")
            .Check(Layers.Architecture);
    }

    /// <summary>runtime の型のファイルとネットワークと process と環境への非依存</summary>
    [Test]
    public void Runtime_types_do_not_reach_files_networks_processes_or_the_environment()
    {
        Types()
            .That()
            .ResideInAssembly(Layers.Named("TypeModeling").Assembly)
            .Should()
            .NotDependOnAny(
                Types(true)
                    .That()
                    .ResideInNamespace("System.IO")
                    .Or()
                    .ResideInNamespace("System.Net")
                    .Or()
                    .HaveFullName("System.Diagnostics.Process")
                    .Or()
                    .HaveFullName("System.Environment")
            )
            .Because("runtime の型は値の表現と変換だけ")
            .Check(Layers.Architecture);
    }

    /// <summary>一つの layer の宣言の外の repository の assembly への依存の禁止の規則</summary>
    /// <param name="layer">規則の対象の layer</param>
    /// <returns>ArchUnitNET の規則</returns>
    private static IArchRule DeclaredReferencesOnly(Layer layer)
    {
        var forbidden = Layers
            .All.Where(other =>
                other != layer
                && !layer.MayReference.Contains(other.AssemblyName, StringComparer.Ordinal)
            )
            .Select(other => other.Assembly)
            .ToArray();
        return Types()
            .That()
            .ResideInAssembly(layer.Assembly)
            .Should()
            .NotDependOnAny(Types().That().ResideInAssembly(forbidden[0], forbidden[1..]))
            .Because(
                $"{layer.AssemblyName} の参照してよい repository の assembly は [{string.Join(", ", layer.MayReference)}] だけ"
            );
    }
}
