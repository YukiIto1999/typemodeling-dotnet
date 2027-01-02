// 二つ以上の要素の場合を欠く NonEmptyList の照合の網羅でない扱い
//@ expect CS8509 #switch
//@ prints only 1
//# shared
using TypeModeling.Domain;

public static partial class Probe
{
    public static string Run() => Describe(NonEmptyList.Create(1));
}
#if NETSTANDARD2_0
namespace System
{
    // list pattern が求め netstandard2.0 に無い System.Index の利用側の polyfill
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
        list switch // #switch
        {
            [var only] => "only " + only,
        };
}
