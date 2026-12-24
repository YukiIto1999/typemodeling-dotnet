using TUnit.Core;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;

namespace TypeModeling.Tests;

/// <summary>生成 union の null の case の値と値型の case の読み出しの検証</summary>
public sealed partial class UnionLaws
{
    /// <summary>生成 union の null の case の値の値を持たない default の union との一致</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.NonBoxingAccess))]
    public void Generated_unions_hold_nothing_for_null_case_values()
    {
        SampleReading[] empty =
        [
            default,
            new((long?)null),
            new((string)null!),
            new((IComparable)null!),
        ];
        foreach (var reading in empty)
        {
            if (
                reading.HasValue
                || reading.Value is not null
                || reading.TryGetValue(out int _)
                || reading.TryGetValue(out long _)
                || reading.TryGetValue(out string? _)
                || reading.TryGetValue(out IComparable? _)
            )
                throw new InvalidOperationException(
                    "null の case の値から作った union が値を持つ。"
                );
        }

        var holder = new SampleHolder<Guid?>((Guid?)null);
        if (holder.HasValue || holder.Value is not null || holder.TryGetValue(out Guid? _))
            throw new InvalidOperationException(
                "null の型引数の case の値から作った union が値を持つ。"
            );
    }

    /// <summary>生成 union の値型の case の HasValue と TryGetValue で読む限りの boxing の不在</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.NonBoxingAccess))]
    public void Generated_unions_read_value_type_cases_without_allocating()
    {
        var reading = new SampleReading(42);
        var holder = new SampleHolder<int>(7);
        var total = Read(reading, holder);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var round = 0; round < 1000; round++)
            total += Read(reading, holder);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (allocated != 0 || total != 1001 * 49)
            throw new InvalidOperationException(
                "値型の case の読み出しが " + allocated + " byte を確保した。合計: " + total
            );

        static long Read(SampleReading reading, SampleHolder<int> holder) =>
            (
                reading.HasValue
                && reading.TryGetValue(out int number)
                && !reading.TryGetValue(out long _)
                    ? number
                    : 0
            ) + (holder.HasValue && holder.TryGetValue(out int held) ? held : 0);
    }
}
