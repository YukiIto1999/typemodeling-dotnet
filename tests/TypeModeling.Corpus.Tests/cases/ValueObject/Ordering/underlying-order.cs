// [Comparable] の値オブジェクトの基底値の順序での並び
// 序数での string の比較と前に並ぶ null と CompareTo と一致する比較の演算子
//@ prints 1,2,10;B,a;True;True;True;-1
//# shared
using System;
using System.Linq;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run()
    {
        var releases = string.Join(",", new[] { 10, 2, 1 }.Select(raw => Get(Release.Parse(raw))).OrderBy(release => release).Select(release => release.Value));
        var labels = string.Join(",", new[] { "a", "B" }.Select(raw => Get(Label.Parse(raw))).OrderBy(label => label).Select(label => label.Value));
        var one = Get(Release.Parse(1));
        var two = Get(Release.Parse(2));
        return releases + ";" + labels + ";" + (one < two) + ";" + (two >= one) + ";" + (null < one) + ";" + Math.Sign(one.CompareTo(two));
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
public sealed partial class Release
{
    public static Result<Release, string> Parse(int value) => Result.Succeeded(new Release(value));
}

[ValueObject, Comparable]
public readonly partial struct Label
{
    public static Result<Label, string> Parse(string value) => Result.Succeeded(new Label(value));
}
