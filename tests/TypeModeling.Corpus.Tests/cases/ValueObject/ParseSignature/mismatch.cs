// Parse が無い、static でない、型引数を持つ、public でない、引数が一つでない、自身の Result を返さない、署名に当たる method が二つある型は、基底値の型が定まらない
//@ expect TYPMOD002 #missing
//@ expect TYPMOD002 #instance
//@ expect TYPMOD002 #generic
//@ expect TYPMOD002 #private
//@ expect TYPMOD002 #two-parameters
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
public sealed partial class Pair // #two-parameters
{
    public static Result<Pair, string> Parse(int first, int second) => throw new NotSupportedException();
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
