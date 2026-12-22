// 閉じた型の印を付けない class と enum は、知っている case を全て挙げても照合が網羅にならず、残りの arm を要る
//@ requires CSharp8
//@ expect CS8509 #class
//@ expect CS8524 #enum
//@ prints started,stopped,low
//# shared
public static class Probe
{
    public static string Run() =>
        Describe(new Started()) + "," + Describe(new Stopped()) + "," + Describe(Level.Low);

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
