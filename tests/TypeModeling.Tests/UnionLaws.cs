using System.Reflection;
using CsCheck;
using TypeModeling.Domain;
using TypeModeling.Specification;
using TUnit.Core;

namespace TypeModeling.Tests;

/// <summary>TypeModeling の union の型（Result と Option）が union の型の約束を実行時に満たすことの検証</summary>
/// <remarks>
/// テストの assembly にも generator の UnionAttribute と IUnion があり、名前で書くとテストの側の型を指すので、
/// TypeModeling の側の型は reflection で名前から引く
/// </remarks>
public sealed class UnionLaws
{
    private const string AttributeName = "System.Runtime.CompilerServices.UnionAttribute";

    private const string InterfaceName = "System.Runtime.CompilerServices.IUnion";

    private static readonly Type[] Unions = [typeof(Result<int, string>), typeof(Option<int>)];

    private static object[] CaseValues(int value) =>
        [new Succeeded<int>(value), new Failed<string>(value.ToString(System.Globalization.CultureInfo.InvariantCulture)), new Some<int>(value), default(None)];

    private static ConstructorInfo[] CreationMembers(Type union) =>
        [.. union.GetConstructors().Where(constructor => constructor.GetParameters().Length == 1)];

    private static object? ValueOf(object union) => union.GetType().GetProperty("Value")!.GetValue(union);

    private static (bool Found, object? Value) TryGet(object union, Type caseType)
    {
        var method = union.GetType().GetMethod("TryGetValue", [caseType.MakeByRefType()])!;
        object?[] arguments = [null];
        var found = (bool)method.Invoke(union, arguments)!;
        return (found, arguments[0]);
    }

    /// <summary>引数一つの公開の作成の member が case 型を定め、作った値の Value はその case の値だけを返す</summary>
    [Test]
    [Verifies(typeof(UnionCapabilities), nameof(UnionCapabilities.CustomUnion))]
    public void Creation_members_define_the_cases_and_Value_returns_the_created_case()
    {
        foreach (var union in Unions)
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

    /// <summary>HasValue と TryGetValue は Value と同じ case を示す</summary>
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

    /// <summary>union の型は名前で認識される UnionAttribute と IUnion を持ち、IUnion.Value で中身を読める</summary>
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
        foreach (var union in Unions)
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
