// 廃止を予告中の [ValueObject<T>] の record を [ValueObject] の class に移しても、同じ入力が同じ値か同じ失敗になり、複製は元の値と等しい
//@ prints a@example.com,True;empty
//# shared
using TypeModeling.Domain;
//# form ValueObjectRecord from CSharp11
[ValueObject<string>]
public sealed partial record Email
{
    private static Result<string, string> Parse(string value) =>
        value.Length == 0 ? (Result<string, string>)Result.Failed("empty") : Result.Succeeded(value);
}

public static class Probe
{
    public static string Run() => Describe(Email.Create("a@example.com")) + ";" + Describe(Email.Create(""));

    private static string Describe(Result<Email, string> result) =>
        result.IsFailed(out var failed, out var email) ? failed.Failure : email.Value + "," + email.Equals(email with { });
}
//# form ValueObjectClass
[ValueObject]
public sealed partial class Email
{
    public static Result<Email, string> Parse(string value) =>
        value.Length == 0 ? (Result<Email, string>)Result.Failed("empty") : Result.Succeeded(new Email(value));
}

public static class Probe
{
    public static string Run() => Describe(Email.Parse("a@example.com")) + ";" + Describe(Email.Parse(""));

    private static string Describe(Result<Email, string> result) =>
        result.IsFailed(out var failed, out var email) ? failed.Failure : email.Value + "," + email.Equals(email);
}
