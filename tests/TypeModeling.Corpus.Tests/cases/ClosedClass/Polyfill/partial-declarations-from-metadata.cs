// 別の assembly の partial の宣言に分けた閉じた class も、その assembly の派生の集合で網羅する
//@ requires CSharp8
//@ prints circle,square
//# shared
public static class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square());

    private static string Describe(Shape shape) =>
        shape switch
        {
            Circle _ => "circle",
            Square _ => "square",
        };
}
//# form ClosedAttribute
//# library
/// <summary>図形</summary>
[System.Serializable, TypeModeling.Domain.Closed]
public abstract partial class Shape { }

// 名前
public abstract partial class Shape
{
    public abstract string Name { get; }
}

partial class Shape { }

public sealed class Circle : Shape
{
    public override string Name => "circle";
}

public sealed class Square : Shape
{
    public override string Name => "square";
}
//# form ClosedModifier
//# library
/// <summary>図形</summary>
[System.Serializable]
public closed partial class Shape { }

// 名前
public closed partial class Shape
{
    public abstract string Name { get; }
}

partial class Shape { }

public sealed class Circle : Shape
{
    public override string Name => "circle";
}

public sealed class Square : Shape
{
    public override string Name => "square";
}
