// 値オブジェクトの型と基底値が等しいときの等しさと等価と一致する hash と Equals と一致する == と !=
//@ prints True;True;True;False;True;False;False;True
//# shared
using System;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var first = Get(Email.Parse("a"));
        var same = Get(Email.Parse("a"));
        var other = Get(Email.Parse("b"));
        object name = Get(Name.Parse("a"));
        return (first == same) + ";" + (first.Equals(same) && ((object)first).Equals(same)) + ";" + (first.GetHashCode() == same.GetHashCode()) + ";"
            + (first == other) + ";" + (first != other) + ";" + first.Equals(name) + ";" + (first == null) + ";"
            + (Get(Count.Parse(1)) == Get(Count.Parse(1)));
    }

    private static T Get<T>(Result<T, string> result)
    {
        if (result.IsFailed(out var failed, out var value))
            throw new InvalidOperationException(failed.Failure);

        return value;
    }
}
//# form ValueEquality
[ValueObject]
public sealed partial class Email
{
    public static Result<Email, string> Parse(string value) => Result.Succeeded(new Email(value));
}

[ValueObject]
public sealed partial class Name
{
    public static Result<Name, string> Parse(string value) => Result.Succeeded(new Name(value));
}

[ValueObject]
public readonly partial struct Count
{
    public static Result<Count, string> Parse(int value) => Result.Succeeded(new Count(value));
}
