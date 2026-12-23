// 外の assembly で NonExhaustive を付けた閉じた class、閉じた enum、union 型は、知っている case を全て挙げても照合に残りの arm を要る
//@ requires CSharp8
//@ expect TYPMOD034 #class
//@ expect TYPMOD034 #enum
//@ expect TYPMOD034 #union
//@ expect TYPMOD034 #statement
//# shared
public static partial class Probe
{
    private static string Describe(Event @event) =>
        @event switch // #class
        {
            Started _ => "started",
            Stopped _ => "stopped",
        };

    private static string Describe(Level level) =>
        level switch // #enum
        {
            Level.Low => "low",
            Level.High => "high",
        };

    private static string Handle(Event @event)
    {
        switch (@event) // #statement
        {
            case Started _:
                return "started";
            case Stopped _:
                return "stopped";
        }

        return "other";
    }
}
//# form NonExhaustiveAttribute
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch // #union
        {
            Cat _ => "cat",
            Dog _ => "dog",
        };
}
//# library
using System.Runtime.CompilerServices;

[TypeModeling.Domain.Closed, TypeModeling.Domain.NonExhaustive]
public abstract class Event { }
public sealed class Started : Event { }
public sealed class Stopped : Event { }

[TypeModeling.Domain.Closed, TypeModeling.Domain.NonExhaustive]
public enum Level
{
    Low,
    High,
}

public sealed class Cat { }
public sealed class Dog { }

[Union, TypeModeling.Domain.NonExhaustive]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}
//# form NonExhaustiveAttribute from CSharp15
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet switch // #union
        {
            Cat _ => "cat",
            Dog _ => "dog",
        };
}
//# library
[TypeModeling.Domain.NonExhaustive]
public closed class Event { }
public sealed class Started : Event { }
public sealed class Stopped : Event { }

[TypeModeling.Domain.Closed, TypeModeling.Domain.NonExhaustive]
public enum Level
{
    Low,
    High,
}

public sealed class Cat { }
public sealed class Dog { }

[TypeModeling.Domain.NonExhaustive]
public union Pet(Cat, Dog);
