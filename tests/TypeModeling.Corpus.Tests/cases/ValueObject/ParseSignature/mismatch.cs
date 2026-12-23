// 基底値の型が定まらない型
// Parse が無い・static でない・型引数を持つ・public でない・引数を取らない・値渡しでない引数を取る・自身の Result を返さない・署名に当たる method が二つある型
//@ expect TYPMOD002 #missing
//@ expect TYPMOD002 #instance
//@ expect TYPMOD002 #generic
//@ expect TYPMOD002 #private
//@ expect TYPMOD002 #no-parameters
//@ expect TYPMOD002 #by-reference
//@ expect TYPMOD002 #return
//@ expect TYPMOD002 #ambiguous
//# shared
using System;
using TypeModeling.Domain;

//# form Parse
[ValueObject]
public sealed partial class Missing // #missing
{
}

[ValueObject]
public sealed partial class Instance // #instance
{
    public Result<Instance, string> Parse(int value) => throw new NotSupportedException();
}

[ValueObject]
public sealed partial class Generic // #generic
{
    public static Result<Generic, string> Parse<T>(int value) => throw new NotSupportedException();
}

[ValueObject]
public sealed partial class Hidden // #private
{
    private static Result<Hidden, string> Parse(int value) => throw new NotSupportedException();
}

[ValueObject]
public sealed partial class Empty // #no-parameters
{
    public static Result<Empty, string> Parse() => throw new NotSupportedException();
}

[ValueObject]
public sealed partial class Pair // #by-reference
{
    public static Result<Pair, string> Parse(int first, ref int second) => throw new NotSupportedException();
}

[ValueObject]
public sealed partial class Raw // #return
{
    public static Result<int, string> Parse(int value) => throw new NotSupportedException();
}

[ValueObject]
public sealed partial class Ambiguous // #ambiguous
{
    public static Result<Ambiguous, string> Parse(int value) => throw new NotSupportedException();

    public static Result<Ambiguous, string> Parse(string value) => throw new NotSupportedException();
}
