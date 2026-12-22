// 閉じた class の全てのコンストラクタは CompilerFeatureRequired("ClosedClasses") を持ち、閉じた class を知らない compiler は派生できない
//@ prints ClosedClasses,ClosedClasses
//# shared
using System.Linq;
using System.Reflection;

public sealed class Circle : Shape
{
    public Circle() : base(1) { }
}

public static class Probe
{
    public static string Run() =>
        string.Join(
            ",",
            typeof(Shape)
                .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .OrderBy(constructor => constructor.GetParameters().Length)
                .Select(Features));

    private static string Features(ConstructorInfo constructor)
    {
        var features = constructor
            .GetCustomAttributesData()
            .Where(attribute => attribute.AttributeType.Name == "CompilerFeatureRequiredAttribute")
            .Select(attribute => "" + attribute.ConstructorArguments[0].Value)
            .ToArray();
        return features.Length == 0 ? "none" : string.Join("|", features);
    }
}
//# form ClosedAttribute
//@ prints none,none
[TypeModeling.Domain.Closed]
public abstract class Shape
{
    protected Shape() { }

    protected Shape(int size) { }
}
//# form ClosedModifier
public closed class Shape
{
    protected Shape() { }

    protected Shape(int size) { }
}
