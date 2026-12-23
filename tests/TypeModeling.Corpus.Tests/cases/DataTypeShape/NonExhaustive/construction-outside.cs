// internal のコンストラクタを持つ閉じない class は、定義した assembly の外からコンストラクタが見えず、派生も構築もできない
//@ expect CS1729 #derive
//@ expect CS1729 #construct
//# shared
public sealed class Paused : Event { } // #derive

public static class Probe
{
    public static Event Start() => new Started(); // #construct
}
//# form OpenType
//# library
public abstract class Event
{
    internal Event() { }
}

public sealed class Started : Event
{
    internal Started() { }
}
