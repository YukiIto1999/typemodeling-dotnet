using System.Reflection;
using System.Text.Json.Serialization;
using TypeModeling.Testing.Repository;

namespace TypeModeling.Testing.Closure;

/// <summary>solution 閉包に対する構造規約の検査</summary>
public static class SolutionClosureConformance
{
    /// <summary>閉じた型を識別する属性名</summary>
    private const string ClosedAttributeMetadataName = "TypeModeling.Domain.ClosedAttribute";

    /// <summary>repo project inventory の閉包所属規約への違反</summary>
    /// <param name="closure">ロード済みの solution 閉包</param>
    /// <param name="repoProjectPaths">repository 内に存在する全 project の相対パス</param>
    /// <param name="excludedProjects">閉包外に置く project の相対パスと除外根拠</param>
    /// <returns>相対パス順の違反一覧</returns>
    public static IReadOnlyList<string> InventoryViolations(
        LoadedSolutionClosure closure,
        IEnumerable<string> repoProjectPaths,
        IReadOnlyDictionary<string, string> excludedProjects
    )
    {
        var repo = repoProjectPaths.ToHashSet(StringComparer.Ordinal);
        var staticClosure = closure.ExpectedProjectPaths.ToHashSet(StringComparer.Ordinal);
        return repo.Except(staticClosure, StringComparer.Ordinal)
            .Except(excludedProjects.Keys, StringComparer.Ordinal)
            .Select(project =>
                $"{project}: repo project is neither in the static closure nor explicitly excluded"
            )
            .Concat(
                excludedProjects
                    .Keys.Except(repo, StringComparer.Ordinal)
                    .Select(project =>
                        $"{project}: exclusion is stale because the repo project does not exist"
                    )
            )
            .Concat(
                excludedProjects
                    .Keys.Intersect(staticClosure, StringComparer.Ordinal)
                    .Select(project => $"{project}: exclusion overlaps the static closure")
            )
            .Concat(
                excludedProjects
                    .Where(exclusion => string.IsNullOrWhiteSpace(exclusion.Value))
                    .Select(exclusion => $"{exclusion.Key}: exclusion has no justification")
            )
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>repository が所有する project の相対パス列挙</summary>
    /// <param name="repoRoot">検査対象 repository の絶対パス</param>
    /// <param name="cancellationToken">処理中止 token</param>
    /// <returns>序数比較で整列した相対パスの非同期取得</returns>
    /// <exception cref="InvalidOperationException">PATH に git が無いか git ls-files の失敗か signal による停止</exception>
    /// <exception cref="OperationCanceledException">
    /// 呼び出し元の取り消し
    /// git の木を止めて終了を待ってからの送出
    /// 取り消し済みの token での git の起動と directory の読み取りの省略
    /// </exception>
    /// <exception cref="TimeoutException">
    /// 30 分以内に終わらない git ls-files
    /// git の木を止めて終了を待ってからの送出
    /// </exception>
    public static Task<IReadOnlyList<string>> RepoProjectPathsAsync(
        string repoRoot,
        CancellationToken cancellationToken
    ) => RepoFileInventory.PathsAsync(repoRoot, "*.csproj", cancellationToken);

    /// <summary>閉じた型階層の登録規約と閉じた class の同一 assembly 規約への違反</summary>
    /// <param name="closure">ロード済みの solution 閉包</param>
    /// <returns>表示文字列順の違反一覧</returns>
    public static IReadOnlyList<string> ClosedHierarchyViolations(LoadedSolutionClosure closure)
    {
        var jsonViolations = closure
            .ReflectionTypes.Where(type =>
                type.GetCustomAttribute<JsonPolymorphicAttribute>(inherit: false) is not null
            )
            .SelectMany(baseType =>
            {
                var registered = baseType
                    .GetCustomAttributes<JsonDerivedTypeAttribute>(inherit: false)
                    .Select(attribute => attribute.DerivedType)
                    .ToHashSet();
                return ConcreteAssignableTypes(closure, baseType)
                    .Where(candidate => !registered.Contains(candidate))
                    .Select(candidate =>
                        $"base {Display(closure, baseType)} <- unregistered subtype {Display(closure, candidate)}"
                    );
            });
        var closedViolations = closure
            .ReflectionTypes.Select(candidate =>
                (Candidate: candidate, Base: Definition(candidate.BaseType))
            )
            .Where(pair =>
                pair.Base is not null
                && HasAttribute(pair.Base, ClosedAttributeMetadataName)
                && pair.Candidate.Assembly != pair.Base.Assembly
            )
            .Select(pair =>
                $"base {Display(closure, pair.Base!)} <- subtype {Display(closure, pair.Candidate)} "
                + "(direct subtype outside the assembly of the closed type)"
            );
        return jsonViolations.Concat(closedViolations).Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>基底型へ代入可能な具象型の列挙</summary>
    /// <param name="closure">ロード済みの solution 閉包</param>
    /// <param name="baseType">代入先の基底型</param>
    /// <returns>閉包内の具象型集合</returns>
    private static IEnumerable<Type> ConcreteAssignableTypes(
        LoadedSolutionClosure closure,
        Type baseType
    ) =>
        closure.ReflectionTypes.Where(candidate =>
            candidate != baseType
            && IsAssignableToDefinition(candidate, baseType)
            && !candidate.IsAbstract
            && !candidate.IsInterface
        );

    // generic union の派生の基底連鎖が指す先は開いた定義でなく型引数つきの構築形
    // 定義へ落とさない照合での generic な閉じた階層の違反の沈黙を防ぐ形
    /// <summary>generic 型定義を考慮した代入可能性の判定</summary>
    /// <param name="candidate">代入元の候補型</param>
    /// <param name="baseType">代入先の基底型</param>
    /// <returns>代入可能な場合に true</returns>
    private static bool IsAssignableToDefinition(Type candidate, Type baseType) =>
        baseType.IsInterface
            ? candidate.GetInterfaces().Any(contract => MatchesDefinition(contract, baseType))
            : BaseChain(candidate).Any(ancestor => MatchesDefinition(ancestor, baseType));

    /// <summary>継承元を object までたどる列挙</summary>
    /// <param name="type">走査開始型</param>
    /// <returns>直接基底型から始まる継承元集合</returns>
    private static IEnumerable<Type> BaseChain(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
            yield return current;
    }

    /// <summary>構築済み generic 型を含む型定義の照合</summary>
    /// <param name="candidate">照合対象の候補型</param>
    /// <param name="baseType">期待する型定義</param>
    /// <returns>型定義が一致する場合に true</returns>
    private static bool MatchesDefinition(Type candidate, Type baseType) =>
        candidate == baseType
        || (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == baseType);

    /// <summary>metadata 名による属性付与の判定</summary>
    /// <param name="type">検査対象型</param>
    /// <param name="attributeMetadataName">属性の metadata 名</param>
    /// <returns>属性が付与されている場合に true</returns>
    private static bool HasAttribute(Type type, string attributeMetadataName) =>
        type.CustomAttributes.Any(attribute =>
            attribute.AttributeType.FullName == attributeMetadataName
        );

    /// <summary>構築済み generic 型の型定義への正規化</summary>
    /// <param name="type">正規化する型</param>
    /// <returns>
    /// generic なら型定義
    /// それ以外はそのままの型
    /// </returns>
    private static Type? Definition(Type? type) =>
        type is { IsGenericType: true, IsGenericTypeDefinition: false }
            ? type.GetGenericTypeDefinition()
            : type;

    /// <summary>違反元 project を含む型名の表示</summary>
    /// <param name="closure">ロード済みの solution 閉包</param>
    /// <param name="type">表示対象型</param>
    /// <returns>違反元を特定できる型名</returns>
    private static string Display(LoadedSolutionClosure closure, Type type)
    {
        var project = closure.Projects.Single(candidate => candidate.Assembly == type.Assembly);
        return $"{type.FullName} (assembly {project.AssemblyName}, source project {project.ProjectPath})";
    }
}
