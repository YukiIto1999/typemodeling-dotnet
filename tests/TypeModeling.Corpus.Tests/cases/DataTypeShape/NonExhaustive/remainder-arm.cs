// 外の assembly で NonExhaustive を付けた型の照合の残りの arm での網羅
// 名前の無い値と後から足す case を受け取る残りの arm
//@ prints started,stopped,unknown,low
//# shared
public static class Probe
{
    public static string Run() =>
        Describe(new Started()) + "," + Describe(new Stopped()) + "," + Describe(Later()) + "," + Describe(Level.Low);

    // 定義側の後の版が足す member の値
    private static Level Later() => (Level)System.Enum.ToObject(typeof(Level), 7);

    private static string Describe(Event @event)
    {
        switch (@event)
        {
            case Started _:
                return "started";
            case Stopped _:
                return "stopped";
            default:
                return "other";
        }
    }

    private static string Describe(Level level)
    {
        switch (level)
        {
            case Level.Low:
                return "low";
            case Level.High:
                return "high";
            default:
                return "unknown";
        }
    }
}
//# form NonExhaustiveAttribute
//# library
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
//# form NonExhaustiveAttribute from CSharp15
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
