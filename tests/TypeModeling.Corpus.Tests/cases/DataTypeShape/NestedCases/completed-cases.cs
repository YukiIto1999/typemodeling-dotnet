// 閉じた型の直下の partial の class への generator による sealed と閉じた型への基底の補完での case
// 型の名前での修飾の参照
//@ prints circle 2,square 3,True
//# shared
public static class Probe
{
    public static string Run() =>
        Describe(new Shape.Circle(2)) + "," + Describe(new Shape.Square(3)) + "," + typeof(Shape.Circle).IsSealed;

    private static string Describe(Shape shape)
    {
        switch (shape)
        {
            case Shape.Circle circle:
                return "circle " + circle.Radius;
            case Shape.Square square:
                return "square " + square.Side;
            default:
                throw new System.InvalidOperationException();
        }
    }
}
//# form NestedPartialCase
[TypeModeling.Domain.Closed]
public abstract partial class Shape
{
    private Shape() { }

    public partial class Circle
    {
        public Circle(int radius) { Radius = radius; }

        public int Radius { get; }
    }

    public partial class Square
    {
        public Square(int side) { Side = side; }

        public int Side { get; }
    }
}
