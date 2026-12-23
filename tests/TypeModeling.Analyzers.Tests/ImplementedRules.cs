using System.Reflection;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TypeModeling.Analyzers.Suppression.Exhaustiveness;

namespace TypeModeling.Analyzers.Tests;

/// <summary>実装が出す診断・抑止・build の診断</summary>
/// <param name="Descriptors">診断の ID ごとの記述子
/// 同じ ID の異なる記述子の全ての並び</param>
/// <param name="Suppressions">抑止の ID ごとの記述子</param>
/// <param name="BuildCodes">build の診断の ID ごとの MSBuild の task の名前(Error か Warning)</param>
internal sealed record ImplementedRules(
    IReadOnlyDictionary<string, IReadOnlyList<DiagnosticDescriptor>> Descriptors,
    IReadOnlyDictionary<string, SuppressionDescriptor> Suppressions,
    IReadOnlyDictionary<string, IReadOnlySet<string>> BuildCodes
)
{
    /// <summary>実装に現れる全ての ID</summary>
    public IEnumerable<string> Ids =>
        Descriptors.Keys.Concat(Suppressions.Keys).Concat(BuildCodes.Keys);

    /// <summary>analyzer の assembly と利用側が取り込む MSBuild のファイルからの収集</summary>
    /// <remarks>
    /// 記述子の集め先は analyzer の SupportedDiagnostics と generator が報告に使う public static field の両方
    /// generator の記述子の置き場所は public static field
    /// 理由: generator の診断が SupportedDiagnostics に現れないこと
    /// </remarks>
    /// <returns>実装の診断の全て</returns>
    public static ImplementedRules Load()
    {
        var types = typeof(ExhaustivenessSuppressor)
            .Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters)
            .ToArray();
        var analyzers = types
            .Where(type =>
                !type.IsAbstract
                && type.GetCustomAttribute<DiagnosticAnalyzerAttribute>() is not null
            )
            .Select(type => (DiagnosticAnalyzer)Activator.CreateInstance(type)!)
            .ToArray();
        var fields = types
            .SelectMany(type =>
                type.GetFields(
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly
                )
            )
            .Where(field => field.FieldType == typeof(DiagnosticDescriptor))
            .Select(field => (DiagnosticDescriptor)field.GetValue(null)!);
        var descriptors = analyzers
            .SelectMany(analyzer => analyzer.SupportedDiagnostics)
            .Concat(fields)
            .Distinct()
            .GroupBy(descriptor => descriptor.Id, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<DiagnosticDescriptor>)[.. group],
                StringComparer.Ordinal
            );
        var suppressions = analyzers
            .OfType<DiagnosticSuppressor>()
            .SelectMany(suppressor => suppressor.SupportedSuppressions)
            .ToDictionary(suppression => suppression.Id, StringComparer.Ordinal);
        return new(descriptors, suppressions, LoadBuildCodes());
    }

    private static Dictionary<string, IReadOnlySet<string>> LoadBuildCodes() =>
        typeof(ImplementedRules)
            .Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("build/", StringComparison.Ordinal))
            .SelectMany(LoadTasks)
            .GroupBy(task => task.Code, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group =>
                    (IReadOnlySet<string>)
                        group.Select(task => task.Name).ToHashSet(StringComparer.Ordinal),
                StringComparer.Ordinal
            );

    private static IEnumerable<(string Code, string Name)> LoadTasks(string resource)
    {
        using var stream = typeof(ImplementedRules).Assembly.GetManifestResourceStream(resource)!;
        return XDocument
            .Load(stream)
            .Descendants()
            .Where(element =>
                element.Name.LocalName is "Error" or "Warning"
                && element.Attribute("Code") is not null
            )
            .Select(element => (element.Attribute("Code")!.Value, element.Name.LocalName))
            .ToArray();
    }
}
