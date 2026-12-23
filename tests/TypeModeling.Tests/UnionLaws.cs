using System.Reflection;
using CsCheck;
using TypeModeling.Domain;
using TypeModeling.Specification;
using TypeModeling.Tests.Samples;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>TypeModeling の union の型（Result と Option）と生成 union が union の型の約束を実行時に満たすことの検証</summary>
/// <remarks>
/// 理由: テストの assembly にもある generator の UnionAttribute と IUnion
/// 名前で書いたときのテストの側の型の指定
/// TypeModeling の側の型の reflection による名前からの解決
/// </remarks>
public sealed class UnionLaws
{
    private const string AttributeName = "System.Runtime.CompilerServices.UnionAttribute";

    private const string InterfaceName = "System.Runtime.CompilerServices.IUnion";

    private static readonly Type[] RuntimeUnions = [typeof(Result<int, string>), typeof(Option<int>)];

    private static readonly Type[] Unions = [.. RuntimeUnions, typeof(SampleReading), typeof(SampleHolder<int>), typeof(SampleHolder<Guid?>)];

    private static object[] CaseValues(int value)
    {
        var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return [new Succeeded<int>(value), new Failed<string>(text), new Some<int>(value), default(None), value, (long)value, text, (decimal)value, new Guid(value, 0, 0, new byte[8])];
    }

    private static ConstructorInfo[] CreationMembers(Type union) =>
        [.. union.GetConstructors().Where(constructor => constructor.GetParameters().Length == 1)];

    private static object? ValueOf(object union) => union.GetType().GetProperty("Value")!.GetValue(union);

    private static (bool Found, object? Value) TryGet(object union, Type caseType)
    {
        var method = union.GetType().GetMethod("TryGetValue", [(Nullable.GetUnderlyingType(caseType) ?? caseType).MakeByRefType()])
            ?? union.GetType().GetMethod("TryGetValue", [caseType.MakeByRefType()])!;
        object?[] arguments = [null];
        var found = (bool)method.Invoke(union, arguments)!;
        return (found, arguments[0]);
    }

    /// <summary>引数一つの公開の作成の member による case 型の決定と作った値の Value のその case の値だけの返却</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.CustomUnion))]
    public void Creation_members_define_the_cases_and_Value_returns_the_created_case()
    {
        foreach (var union in RuntimeUnions)
        {
            var caseTypes = CreationMembers(union).Select(constructor => constructor.GetParameters()[0].ParameterType).ToArray();
            if (caseTypes.Length != 2 || union.GetProperty("Value")?.PropertyType != typeof(object))
                throw new InvalidOperationException(union + " の case 型か Value の型が union の型の形でない。");
        }

        Gen.Int.Sample(value =>
            Unions.All(union => CreationMembers(union).All(constructor =>
            {
                var caseType = constructor.GetParameters()[0].ParameterType;
                return CaseValues(value).Where(caseType.IsInstanceOfType).All(caseValue =>
                    Equals(ValueOf(constructor.Invoke([caseValue])), caseValue));
            })));
    }

    /// <summary>HasValue と TryGetValue の Value と同じ case の表示</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.NonBoxingAccess))]
    public void HasValue_and_TryGetValue_agree_with_Value()
    {
        Gen.Int.Sample(value =>
            Unions.All(union => CreationMembers(union).All(constructor =>
            {
                var caseTypes = CreationMembers(union).Select(member => member.GetParameters()[0].ParameterType).ToArray();
                var caseType = constructor.GetParameters()[0].ParameterType;
                return CaseValues(value).Where(caseType.IsInstanceOfType).All(caseValue =>
                {
                    var created = constructor.Invoke([caseValue]);
                    var held = ValueOf(created);
                    var hasValue = (bool)union.GetProperty("HasValue")!.GetValue(created)!;
                    return hasValue == (held is not null) && caseTypes.All(other =>
                    {
                        var (found, got) = TryGet(created, other);
                        return found == other.IsInstanceOfType(held) && (!found || Equals(got, held));
                    });
                });
            })));
    }

    /// <summary>生成 union の null の case の値の値を持たない default の union との一致</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.NonBoxingAccess))]
    public void Generated_unions_hold_nothing_for_null_case_values()
    {
        SampleReading[] empty = [default, new((long?)null), new((string)null!), new((IComparable)null!)];
        foreach (var reading in empty)
        {
            if (reading.HasValue || reading.Value is not null || reading.TryGetValue(out int _) || reading.TryGetValue(out long _) || reading.TryGetValue(out string? _) || reading.TryGetValue(out IComparable? _))
                throw new InvalidOperationException("null の case の値から作った union が値を持つ。");
        }

        var holder = new SampleHolder<Guid?>((Guid?)null);
        if (holder.HasValue || holder.Value is not null || holder.TryGetValue(out Guid? _))
            throw new InvalidOperationException("null の型引数の case の値から作った union が値を持つ。");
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
            throw new InvalidOperationException("値型の case の読み出しが " + allocated + " byte を確保した。合計: " + total);

        static long Read(SampleReading reading, SampleHolder<int> holder) =>
            (reading.HasValue && reading.TryGetValue(out int number) && !reading.TryGetValue(out long _) ? number : 0) +
            (holder.HasValue && holder.TryGetValue(out int held) ? held : 0);
    }

    /// <summary>union の型の名前で認識される UnionAttribute と IUnion の保持と IUnion.Value での中身の読み取り</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.Polyfill))]
    public void Unions_carry_the_attribute_and_interface_recognized_by_name()
    {
#if NET11_0_OR_GREATER
        var expectedAssembly = typeof(object).Assembly;
        const bool expectedPublic = true;
#else
        var expectedAssembly = typeof(Result<,>).Assembly;
        const bool expectedPublic = false;
#endif
        foreach (var union in RuntimeUnions)
        {
            var attribute = union.GetCustomAttributes(inherit: false).Select(item => item.GetType()).SingleOrDefault(type => type.FullName == AttributeName);
            var contract = union.GetInterfaces().SingleOrDefault(type => type.FullName == InterfaceName);
            if (attribute is null || contract is null)
                throw new InvalidOperationException(union + " が " + AttributeName + " か " + InterfaceName + " を持たない。");

            if (attribute.Assembly != expectedAssembly || contract.Assembly != expectedAssembly || contract.IsPublic != expectedPublic)
                throw new InvalidOperationException(union + " の union の型の定義が " + expectedAssembly.GetName().Name + " から来ていない: " + contract.Assembly.GetName().Name);
        }

        Gen.Int.Sample(value =>
            Unions.All(union =>
            {
                var read = union.GetInterfaces().Single(type => type.FullName == InterfaceName).GetProperty("Value")!;
                return CreationMembers(union).All(constructor =>
                {
                    var caseType = constructor.GetParameters()[0].ParameterType;
                    return CaseValues(value).Where(caseType.IsInstanceOfType).All(caseValue =>
                    {
                        var created = constructor.Invoke([caseValue]);
                        return Equals(read.GetValue(created), ValueOf(created));
                    });
                });
            }));
    }
}
