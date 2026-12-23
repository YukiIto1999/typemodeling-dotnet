// 外の assembly で NonExhaustive を付けた型の switch 式は残りの arm で網羅になり、残りの arm は到達できる
//@ requires CSharp8
//@ prints started,unknown,cat
//# shared
public static partial class Probe
{
    public static string Run() => Describe(new Started()) + "," + Describe(Later()) + "," + Describe(new Pet(new Cat()));

    // 定義側の後の版が足す member の値
    private static Level Later() => (Level)System.Enum.ToObject(typeof(Level), 7);

    private static string Describe(Event @event) =>
        @event switch
        {
            Started _ => "started",
            Stopped _ => "stopped",
            _ => "other",
        };

    private static string Describe(Level level) =>
        level switch
        {
            Level.Low => "low",
            Level.High => "high",
            _ => "unknown",
        };
}
//# form NonExhaustiveAttribute
public static partial class Probe
{
    private static string Describe(Pet pet) =>
        pet.Value switch
        {
            Cat _ => "cat",
            Dog _ => "dog",
            _ => "other",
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
        pet switch
        {
            Cat _ => "cat",
            Dog _ => "dog",
            _ => "other",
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
