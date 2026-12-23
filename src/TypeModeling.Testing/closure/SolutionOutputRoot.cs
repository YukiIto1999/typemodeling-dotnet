using System.Diagnostics;
using System.Globalization;

namespace TypeModeling.Testing.Closure;

/// <summary>solution build の出力を置く、process が所有する一時 directory</summary>
/// <remarks>
/// 出力の assembly とその依存は、収集されない load context が process の間に後から読むので、
/// directory は process の終了時に消す。
/// 名前に所有 process の ID を持たせ、kill などで終了時の削除が走らなかった directory は、
/// 次の作成時に、その ID の process がもう動いていなければ消す。
/// directory は、名前の末尾を予測できない文字列にして既にある名前なら作らない一つの操作で、
/// 作成の時点から所有者だけが読み書きと列挙をできる権限で作る。
/// 共有の一時 directory の他の利用者は、build の出力を読むことも、名前を先に置いて差し替えることもできない。
/// </remarks>
internal static class SolutionOutputRoot
{
    /// <summary>出力 directory の名前の接頭辞</summary>
    private const string Prefix = "typemodeling-solution-closure-";

    /// <summary>process の終了時に消える出力 directory の作成</summary>
    /// <returns>作成した出力 directory の絶対 path</returns>
    internal static string Create()
    {
        var outputRoot = Directory.CreateTempSubdirectory(
            Prefix + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "-");
        AppDomain.CurrentDomain.ProcessExit += (_, _) => TryDelete(outputRoot.FullName);
        if (outputRoot.Parent is { } tempRoot)
            DeleteAbandoned(tempRoot);
        return outputRoot.FullName;
    }

    /// <summary>所有 process が動いていない出力 directory の削除</summary>
    /// <param name="tempRoot">出力 directory を置く一時 directory</param>
    private static void DeleteAbandoned(DirectoryInfo tempRoot)
    {
        foreach (var directory in tempRoot.EnumerateDirectories(Prefix + "*"))
        {
            if (OwnerProcessId(directory.Name) is { } processId
                && !IsRunning(processId))
            {
                TryDelete(directory.FullName);
            }
        }
    }

    /// <summary>出力 directory の名前からの所有 process ID の読み取り</summary>
    /// <param name="name">出力 directory の名前</param>
    /// <returns>所有 process ID、名前に含まない場合は null</returns>
    private static int? OwnerProcessId(string name)
    {
        var rest = name.AsSpan(Prefix.Length);
        var separator = rest.IndexOf('-');
        return separator > 0
            && int.TryParse(
                rest[..separator],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var processId)
            ? processId
            : null;
    }

    /// <summary>process の稼働の判定</summary>
    /// <param name="processId">process ID</param>
    /// <returns>その ID の process が動いている場合に true</returns>
    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>出力 directory の削除の試行</summary>
    /// <param name="directory">削除する出力 directory</param>
    /// <remarks>
    /// 他の process が同時に消した場合、別の利用者の directory で権限がない場合、
    /// ロード中の assembly を OS が錠で守る場合は残し、次の作成時の削除に任せる。
    /// </remarks>
    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // 同時の削除、または OS の錠による失敗。次の作成時の削除に任せる
        }
        catch (UnauthorizedAccessException)
        {
            // 別の利用者の directory。その利用者の作成時の削除に任せる
        }
    }
}
