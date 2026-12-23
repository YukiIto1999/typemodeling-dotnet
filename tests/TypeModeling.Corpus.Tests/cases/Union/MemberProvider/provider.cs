// union の型が直接含み実装する IUnionMembers は member provider で、作成の member は provider の static の Create である
//@ prints 1,error
//# shared
using System;
using System.Runtime.CompilerServices;

public static partial class Probe
{
    public static string Run() =>
        Describe(Outcome<int>.IUnionMembers.Create(1)) + "," + Describe(Outcome<int>.IUnionMembers.Create(new InvalidOperationException()));
}
//# form MemberProvider
public static partial class Probe
{
    private static string Describe(Outcome<int> outcome) => ((Outcome<int>.IUnionMembers)outcome).Value is int number ? number.ToString() : "error";
}

[Union]
public sealed class Outcome<T> : Outcome<T>.IUnionMembers
{
    private Outcome(object? value)
    {
        Value = value;
    }

    public object? Value { get; }

    public interface IUnionMembers
    {
        static Outcome<T> Create(T value) => new Outcome<T>(value);

        static Outcome<T> Create(Exception error) => new Outcome<T>(error);

        object? Value { get; }
    }
}
//# form ProviderMatching
public static partial class Probe
{
    private static string Describe(Outcome<int> outcome) => outcome is int number ? number.ToString() : "error";
}

[Union]
public sealed class Outcome<T> : Outcome<T>.IUnionMembers
{
    private Outcome(object? value)
    {
        Value = value;
    }

    public object? Value { get; }

    public interface IUnionMembers
    {
        static Outcome<T> Create(T value) => new Outcome<T>(value);

        static Outcome<T> Create(Exception error) => new Outcome<T>(error);

        object? Value { get; }
    }
}
