// 参照型の union の層も内側の arm ごとの一つの入れ子の pattern の arm への書き換えと同じ値への当たり
//@ requires CSharp8
//@ prints circle of Bob,square,error
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

public sealed class Circle { }

public readonly struct Square { }

public sealed class Error { }

[Union]
public sealed class Shape : IUnion
{
    public Shape(Circle value) { Value = value; }

    public Shape(Square value) { Value = value; }

    public object? Value { get; }
}

public sealed class Adopted
{
    public Adopted(Shape shape, string owner)
    {
        Shape = shape;
        Owner = owner;
    }

    public Shape Shape { get; }

    public string Owner { get; }
}

[Union]
public sealed class Outcome : IUnion
{
    public Outcome(Adopted value) { Value = value; }

    public Outcome(Error value) { Value = value; }

    public object? Value { get; }
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            new[]
            {
                new Outcome(new Adopted(new Shape(new Circle()), "Bob")),
                new Outcome(new Adopted(new Shape(new Square()), "Ann")),
                new Outcome(new Error()),
            }.Select(Describe));
}
//# form LayeredValueMatching
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome.Value switch
        {
            Adopted adopted => adopted.Shape.Value switch
            {
                Circle _ => "circle of " + adopted.Owner,
                _ => "square",
            },
            Error _ => "error",
        };
}
//# form NestedUnionPattern
public static partial class Probe
{
    private static string Describe(Outcome outcome) =>
        outcome switch
        {
            Adopted { Shape: Circle _ } adopted => "circle of " + adopted.Owner,
            Adopted { Shape: _ } => "square",
            Error _ => "error",
        };
}
