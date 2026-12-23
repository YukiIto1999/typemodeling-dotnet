// 必ず case を持つ Result の値と default と引数なしの構築で case を持たない値を作れない形
//@ expect TYPMOD015 #default-expression
//@ expect TYPMOD015 #default-literal
//@ expect TYPMOD015 #parameterless
//# shared
using TypeModeling.Domain;

//# form InitializedResult
public static class Probe
{
    public static Result<int, string> Initialized() => Result.Succeeded(0);

    public static Result<int, string> FromDefaultExpression() => default(Result<int, string>); // #default-expression

    public static Result<int, string> FromDefaultLiteral() => default; // #default-literal

    public static Result<int, string> Blank() => new Result<int, string>(); // #parameterless
}
