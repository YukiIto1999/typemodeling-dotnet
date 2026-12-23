// interface 型の case の値は、C# 15 より前は case のコンストラクタで、C# 15 は union 変換で union にする
//@ prints animal,rock
//# shared
using System.Runtime.CompilerServices;

public interface IAnimal { }
public sealed class Cat : IAnimal { }
public sealed class Rock { }

[Union]
public partial struct Thing
{
    partial void Case(IAnimal value);
    partial void Case(Rock value);
}

public static partial class Probe
{
    public static string Run() => Name(FromAnimal(new Cat())) + "," + Name(new Rock());

    private static string Name(Thing thing) => thing.Value is IAnimal ? "animal" : "rock";
}
//# shared language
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
