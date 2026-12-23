// 外の assembly で NonExhaustive を付けた class も、定義した assembly が用意した生成の method と property の参照で使える
//@ prints default,named
//# shared
public static class Probe
{
    public static string Run() => Options.Default.Name + "," + Options.Named("named").Name;
}
//# form NonExhaustiveAttribute
//# library
[TypeModeling.Domain.NonExhaustive]
public sealed class Options
{
    private Options(string name) { Name = name; }

    public static Options Default { get { return new Options("default"); } }

    public string Name { get; }

    public static Options Named(string name) { return new Options(name); }
}
