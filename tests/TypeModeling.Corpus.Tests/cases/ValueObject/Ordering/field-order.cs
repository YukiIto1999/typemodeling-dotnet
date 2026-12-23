// 複数 field の [Comparable] の値オブジェクトの Parse の引数の順の辞書式の順序での並び
//@ prints 1/z,2/a,2/b;True;True
//# shared
using System;
using System.Linq;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var keys = new[] { Get(Key.Parse(2, "b")), Get(Key.Parse(1, "z")), Get(Key.Parse(2, "a")) };
        var sorted = keys.OrderBy(key => key).ToArray();
        return string.Join(",", sorted.Select(key => key.Major + "/" + key.Minor)) + ";" + (sorted[0] < sorted[1]) + ";"
            + (Get(Key.Parse(2, "a")).CompareTo(Get(Key.Parse(2, "a"))) == 0);
    }

    private static T Get<T>(Result<T, string> result)
    {
        if (result.IsFailed(out var failed, out var value))
            throw new InvalidOperationException(failed.Failure);

        return value;
    }
}
//# form ComparableValueObject
[ValueObject, Comparable]
public sealed partial class Key
{
    public static Result<Key, string> Parse(int major, string minor) => Result.Succeeded(new Key(major, minor));
}
