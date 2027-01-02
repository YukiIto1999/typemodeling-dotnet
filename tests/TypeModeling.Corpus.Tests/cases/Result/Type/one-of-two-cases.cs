// 成功の Succeeded か想定内の失敗の Failed のどちらか一方を持つ Result
//@ prints succeeded 42;failed 数以外の入力
//# shared
using TypeModeling.Domain;

//# form ResultType
public static class Probe
{
    public static string Run() => Describe(Result.Succeeded(42)) + ";" + Describe(Result.Failed("数以外の入力"));

    private static string Describe(Result<int, string> parsed)
    {
        var value = parsed.Value;
        if (value is Succeeded<int> succeeded)
        {
            return "succeeded " + succeeded.Value;
        }

        if (value is Failed<string> failed)
        {
            return "failed " + failed.Failure;
        }

        return "none";
    }
}
