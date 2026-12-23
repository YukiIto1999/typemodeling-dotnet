// 既定で無効の TYPMOD021 を有効にした後に #pragma で戻しても TYPMOD022 にならない形
//@ enable TYPMOD021
//@ prints circle,other
//# shared
using TypeModeling.Domain;

[Closed]
public abstract class Shape { }

public sealed class Circle : Shape { }

public sealed class Square : Shape { }

public static partial class Probe
{
    public static string Run() => Describe(new Circle()) + "," + Describe(new Square());
}
//# form GuardedDiagnostics
public static partial class Probe
{
    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Circle _:
                return "circle";
#pragma warning disable TYPMOD021
            default:
                return "other";
#pragma warning restore TYPMOD021
        }
    }
}
