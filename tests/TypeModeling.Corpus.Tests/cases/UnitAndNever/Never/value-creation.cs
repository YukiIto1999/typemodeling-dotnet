// Never と値を持たない struct の値の null・default・cast・as・引数なしの構築で作れない形
//@ expect TYPMOD029 #null
//@ expect CS8603 #null nullable
//@ expect TYPMOD029 #default-literal
//@ expect CS8603 #default-literal nullable
//@ expect TYPMOD029 #default-expression
//@ expect CS8603 #default-expression nullable
//@ expect TYPMOD029 #cast
//@ expect TYPMOD029 #as
//@ expect CS8603 #as nullable
//@ expect TYPMOD029 #argument
//@ expect CS8625 #argument nullable
//@ expect TYPMOD029 #failed-default
//@ expect TYPMOD029 #failed-parameterless
//# shared
using TypeModeling.Domain;

//# form Never
public static class Probe
{
    public static Never FromNull() => null; // #null

    public static Never FromDefaultLiteral() => default; // #default-literal

    public static Never FromDefaultExpression() => default(Never); // #default-expression

    public static Never FromCast(object value) => (Never)value; // #cast

    public static Never FromAs(object value) => value as Never; // #as

    public static Result<int, Never> FromArgument() => Result.Failed<Never>(null); // #argument

    public static Failed<Never> EmptyFailure() => default(Failed<Never>); // #failed-default

    public static Failed<Never> BlankFailure() => new Failed<Never>(); // #failed-parameterless
}
