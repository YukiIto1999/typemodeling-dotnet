// 一つの要素と二つ以上の要素の場合を挙げた NonEmptyList の照合の網羅と CS8509 の TYPMOD101 による抑止
//@ prints only 1,1..3
//# shared
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(NonEmptyList.Create(1)) + "," + Describe(NonEmptyList.Create(1, 2, 3));
}
#if NETSTANDARD2_0
namespace System
{
    // netstandard2.0 は list pattern が求める System.Index を持たないので、利用側の polyfill を置く
    internal readonly struct Index
    {
        private readonly int value;

        public Index(int value, bool fromEnd = false) => this.value = fromEnd ? ~value : value;

        public int GetOffset(int length) => value < 0 ? length + value + 1 : value;
    }
}
#endif
//# form ListPattern
public static partial class Probe
{
    private static string Describe(NonEmptyList<int> list) =>
        list switch
        {
            [var only] => "only " + only,
            [var head, .., var last] => head + ".." + last,
        };
}
