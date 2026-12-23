// 値オブジェクトの一つの基底値の包みと Parse の検証を通った値だけの型の値
// generator が作る private コンストラクタと Value
//@ prints a@example.com;empty
//# shared
using TypeModeling.Domain;

public static class Probe
{
    public static string Run() => Describe(Email.Parse("a@example.com")) + ";" + Describe(Email.Parse(""));

    private static string Describe(Result<Email, string> result) =>
        result.IsFailed(out var failed, out var email) ? failed.Failure : email.Value;
}
//# form ValueObjectClass
[ValueObject]
public sealed partial class Email
{
    public static Result<Email, string> Parse(string value) =>
        value.Length == 0 ? (Result<Email, string>)Result.Failed("empty") : Result.Succeeded(new Email(value));
}
