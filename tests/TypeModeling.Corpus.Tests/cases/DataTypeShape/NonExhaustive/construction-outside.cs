// 外の assembly で NonExhaustive を付けた class と record の member の数に依る構築・with・分解・派生の外での禁止
//@ requires CSharp9
//@ expect TYPMOD035 #derive
//@ expect TYPMOD035 #construct
//@ expect TYPMOD035 #target-typed
//@ expect TYPMOD035 #with
//@ expect TYPMOD035 #deconstruct
//@ expect TYPMOD035 #positional
//# shared
public sealed class Custom : Options // #derive
{
    public Custom() : base("custom") { }
}

public static class Probe
{
    public static string Build(Settings settings, Options options)
    {
        var created = new Options("a"); // #construct
        Options targetTyped = new("b"); // #target-typed
        var copy = settings with { Size = 2 }; // #with
        var (name, size) = options; // #deconstruct
        var positional = options is Options(var n, _) ? n : ""; // #positional
        return created.Name + targetTyped.Name + copy.Name + name + size + positional;
    }
}
//# form NonExhaustiveAttribute
//# library
#if NETSTANDARD2_0
namespace System.Runtime.CompilerServices
{
    // init が求め netstandard2.0 に無い IsExternalInit の定義側の polyfill
    internal static class IsExternalInit
    {
    }
}
#endif

[TypeModeling.Domain.NonExhaustive]
public class Options
{
    public Options(string name) { Name = name; }

    public string Name { get; }

    public void Deconstruct(out string name, out int size)
    {
        name = Name;
        size = Name.Length;
    }
}

[TypeModeling.Domain.NonExhaustive]
public sealed record Settings(string Name, int Size);
