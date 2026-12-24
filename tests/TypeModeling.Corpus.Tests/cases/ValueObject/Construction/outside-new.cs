// 値オブジェクトの Parse での作成
// 宣言の外の new の compile できない形(private のコンストラクタ)
// private に届く入れ子の型の new の 024 による拒否
//@ expect CS0122 #outside
//@ expect TYPMOD024 #nested
//# shared
using TypeModeling.Domain;

public static class Probe
{
    public static Result<Email, string> Parsed() => Email.Parse("a@example.com");

    public static Email Outside() => new Email("a@example.com"); // #outside
}
//# form ConstructionThroughParse
[ValueObject]
public sealed partial class Email
{
    public static Result<Email, string> Parse(string value) =>
        value.Length == 0 ? (Result<Email, string>)Result.Failed("empty") : Result.Succeeded(new Email(value));

    public static class Builder
    {
        public static Email Unchecked(string value) => new Email(value); // #nested
    }
}
