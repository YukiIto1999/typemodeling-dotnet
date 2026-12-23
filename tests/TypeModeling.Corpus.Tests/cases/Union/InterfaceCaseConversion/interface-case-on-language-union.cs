// 言語の union でも interface 型の case の値の C# 15 の union 変換での union
//@ requires CSharp15
//@ prints animal,rock
//# shared
public interface IAnimal { }
public sealed class Cat : IAnimal { }
public sealed class Rock { }

public union Thing(IAnimal, Rock);

public static partial class Probe
{
    public static string Run() => Name(FromAnimal(new Cat())) + "," + Name(new Rock());

    private static string Name(Thing thing) => thing.Value is IAnimal ? "animal" : "rock";
}
//# form InterfaceCaseConstructor
public static partial class Probe
{
    private static Thing FromAnimal(IAnimal animal) => new Thing(animal);
}
//# form InterfaceCaseImplicitConversion
public static partial class Probe
{
    private static Thing FromAnimal(IAnimal animal) => animal;
}
