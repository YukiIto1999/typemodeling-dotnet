// 単位の違う値の演算の型が合わず compile できない形
// 数でない基底値の型と [ValueObject] の無い型の [Quantity] の拒否(演算子を生まない宣言)
//@ expect CS0019 #mixed
//@ expect TYPMOD056 #text
//@ expect TYPMOD056 #plain
//# shared
using TypeModeling.Domain;

public static class Probe
{
    public static Meters Mixed(Meters length, Seconds time) => length + time; // #mixed
}
//# form Quantity
[ValueObject, Quantity]
public readonly partial struct Meters
{
    public static Result<Meters, string> Parse(int value) => Result.Succeeded(new Meters(value));
}

[ValueObject, Quantity]
public readonly partial struct Seconds
{
    public static Result<Seconds, string> Parse(int value) => Result.Succeeded(new Seconds(value));
}

[ValueObject, Quantity] // #text
public sealed partial class Word
{
    public static Result<Word, string> Parse(string value) => Result.Succeeded(new Word(value));
}

[Quantity] // #plain
public sealed class Plain
{
}
