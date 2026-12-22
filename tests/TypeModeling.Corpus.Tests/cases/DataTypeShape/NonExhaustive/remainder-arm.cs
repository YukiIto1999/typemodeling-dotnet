// 閉じない型の照合は残りの arm で網羅になり、後から足した case は残りの arm が受け取る
//@ prints started,other,unknown
//# shared
public sealed class Paused : Event { }

public static class Probe
{
    public static string Run() =>
        Describe(new Started()) + "," + Describe(new Paused()) + "," + Describe((Level)7);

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
//# form OpenType
public abstract class Event
{
    internal Event() { }
}

public sealed class Started : Event { }

public sealed class Stopped : Event { }

public enum Level
{
    Low,
    High,
}
