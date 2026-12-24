namespace TypeModeling.Corpus.Tests;

/// <summary>net11.0 の実行時で probe を動かす実行役の source</summary>
internal static partial class Net11Probes
{
    /// <summary>
    /// 標準入力の一行ごとの probe の実行と標準出力の一行の base64 の戻り値
    /// 標準入力の終わりでの終了
    /// </summary>
    private const string RunnerSource = """
        using System;
        using System.IO;
        using System.Reflection;
        using System.Runtime.Loader;
        using System.Text;

        public static class ProbeRunner
        {
            public static void Main()
            {
                string line;
                while ((line = Console.In.ReadLine()) != null)
                {
                    var parts = line.Split('\t');
                    Console.Out.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(Run(parts[0], parts[1], parts[2]))));
                    Console.Out.Flush();
                }
            }

            private static string Run(string probe, string typeModeling, string library)
            {
                var context = new ProbeContext(typeModeling, library);
                try
                {
                    var run = context.LoadFromStream(new MemoryStream(File.ReadAllBytes(probe))).GetType("Probe")?.GetMethod("Run", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
                    return run == null ? "(public static string Probe.Run() が無い)" : run.Invoke(null, null) as string ?? "(null)";
                }
                catch (TargetInvocationException exception)
                {
                    return $"(例外: {exception.InnerException?.GetType().Name}: {exception.InnerException?.Message})";
                }
                catch (Exception exception)
                {
                    return $"(読み込みの失敗: {exception.GetType().Name}: {exception.Message})";
                }
                finally
                {
                    context.Unload();
                }
            }

            private sealed class ProbeContext : AssemblyLoadContext
            {
                private readonly string _typeModeling;
                private readonly string _library;

                public ProbeContext(string typeModeling, string library) : base("corpus-probe", isCollectible: true)
                {
                    _typeModeling = typeModeling;
                    _library = library;
                }

                protected override Assembly Load(AssemblyName assemblyName)
                {
                    if (assemblyName.Name == "Library" && _library.Length > 0)
                    {
                        return LoadFromStream(new MemoryStream(File.ReadAllBytes(_library)));
                    }

                    var path = _typeModeling.Length > 0 ? Path.Combine(_typeModeling, assemblyName.Name + ".dll") : "";
                    return path.Length > 0 && File.Exists(path) ? LoadFromAssemblyPath(path) : null;
                }
            }
        }
        """;
}
