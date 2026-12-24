// Parse を経ない struct の値オブジェクトを作る default と default(T) と引数なしの new
//@ expect TYPMOD032 #default-expression
//@ expect TYPMOD032 #default-literal
//@ expect TYPMOD032 #parameterless
//# shared
using TypeModeling.Domain;

public static class Probe
{
    public static Count FromDefaultExpression() => default(Count); // #default-expression

    public static Count FromDefaultLiteral() => default; // #default-literal

    public static Count Blank() => new Count(); // #parameterless
}
//# form ValueObjectStruct
[ValueObject]
public readonly partial struct Count
{
    public static Result<Count, string> Parse(int value) =>
        value < 0 ? (Result<Count, string>)Result.Failed("negative") : Result.Succeeded(new Count(value));
}
