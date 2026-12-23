using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using TypeModeling.Specification;

namespace TypeModeling.Corpus.Tests;

/// <summary>compile した probe の Probe.Run の実行</summary>
internal static partial class CellCompilation
{
    /// <summary>compile した assembly の Probe.Run() の使い捨ての load context での実行</summary>
    /// <param name="compiled">
    /// compile の結果
    /// props が error に上げた compiler の診断を既定の重大度に戻した emit
    /// </param>
    /// <param name="runtime">
    /// compile した実行時
    /// netstandard2.0 のときの TypeModeling の netstandard2.0 の build の読み込み
    /// net11.0 のときの net11.0 の実行時の子 process での TypeModeling の net11.0 の build の読み込み
    /// </param>
    /// <param name="tooling">compile に TypeModeling を加えたか</param>
    /// <returns>戻り値か実行できない理由</returns>
    public static async Task<string> Run(Compiled compiled, Runtime runtime, Tooling tooling)
    {
        using var image = new MemoryStream();
        var emitted = ForEmit(compiled.Compilation).Emit(image);
        if (!emitted.Success)
        {
            return $"(emit の失敗: {string.Join(", ", emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Id))})";
        }

        if (runtime == Runtime.Net11)
        {
            return await Net11Probes
                .Run(
                    image.ToArray(),
                    compiled.LibraryImage,
                    tooling == Tooling.Library ? CorpusHost.AssetDirectory(runtime) : null
                )
                .ConfigureAwait(false);
        }

        image.Position = 0;
        var context = new ProbeLoadContext(
            runtime == Runtime.NetStandard20 ? CorpusHost.AssetDirectory(runtime) : null,
            compiled.LibraryImage
        );
        try
        {
            var run = context
                .LoadFromStream(image)
                .GetType("Probe")
                ?.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
            return run is null
                ? "(public static string Probe.Run() が無い)"
                : run.Invoke(null, null) as string ?? "(null)";
        }
        catch (TargetInvocationException exception)
        {
            return $"(例外: {exception.InnerException?.GetType().Name}: {exception.InnerException?.Message})";
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>
    /// probe の使い捨ての load context
    /// TypeModeling だけの指定の置き場の build からの読み込みと Library の image からの読み込み
    /// 他の assembly の host との共有
    /// </summary>
    /// <param name="typeModelingDirectory">
    /// TypeModeling の build の置き場
    /// null のときの host の net10.0 の build
    /// </param>
    /// <param name="libraryImage">
    /// probe が参照する assembly「Library」の image
    /// 参照しないときの null
    /// </param>
    private sealed class ProbeLoadContext(string? typeModelingDirectory, byte[]? libraryImage)
        : AssemblyLoadContext("corpus-probe", isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name switch
            {
                "TypeModeling" when typeModelingDirectory is not null => LoadFromAssemblyPath(
                    Path.Combine(typeModelingDirectory, "TypeModeling.dll")
                ),
                LibraryName when libraryImage is not null => LoadFromStream(
                    new MemoryStream(libraryImage)
                ),
                _ => null,
            };
    }
}
