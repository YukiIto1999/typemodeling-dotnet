// null を取る case 型を持つ union の Value への null の照合(単独の case null: のラベルを含む)の書き換えない形
// 理由: union への照合でも null の case の値に当たる照合
//@ requires CSharp8
//@ prints none|none|none,text a|text|text,one|one|other
//# shared
using System.Linq;
using System.Runtime.CompilerServices;

[Union]
public partial struct Note
{
    partial void Case(string? value);
    partial void Case(int value);
}

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Note((string?)null), new Note("a"), new Note(1) }.Select(note => InStatement(note) + "|" + InExpression(note) + "|" + InIs(note)));
}
//# shared language
using System.Linq;

public union Note(string?, int);

public static partial class Probe
{
    public static string Run() =>
        string.Join(",", new[] { new Note((string?)null), new Note("a"), new Note(1) }.Select(note => InStatement(note) + "|" + InExpression(note) + "|" + InIs(note)));
}
//# form ValueMatching
public static partial class Probe
{
    private static string InStatement(Note note)
    {
        switch (note.Value)
        {
            case null:
                return "none";
            case string s:
                return "text " + s;
            default:
                return "one";
        }
    }

    private static string InExpression(Note note) =>
        note.Value switch
        {
            null => "none",
            string _ => "text",
            _ => "one",
        };

    private static string InIs(Note note) => note.Value is null ? "none" : note.Value is string ? "text" : "other";
}
//# form UnionMatching
public static partial class Probe
{
    private static string InStatement(Note note)
    {
        switch (note)
        {
            case null:
                return "none";
            case string s:
                return "text " + s;
            default:
                return "one";
        }
    }

    private static string InExpression(Note note) =>
        note switch
        {
            null => "none",
            string _ => "text",
            _ => "one",
        };

    private static string InIs(Note note) => note is null ? "none" : note is string ? "text" : "other";
}
