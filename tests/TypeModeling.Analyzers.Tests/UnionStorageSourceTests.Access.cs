using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>他の case の保持の場所にある値の TryGetValue での取り出し</summary>
public sealed partial class UnionStorageSourceTests
{
    /// <summary>値型の case の値の interface・object・型引数の case 型としての取り出しと別の値型としての不一致</summary>
    [Test]
    public async Task TryGetValue_finds_a_value_type_case_through_a_reference_or_generic_case_type()
    {
        var failures = Execute(
            """
            using System;
            using System.Runtime.CompilerServices;

            [Union]
            public readonly partial struct Sortable
            {
                partial void Case(int number);
                partial void Case(long wide);
                partial void Case(IComparable comparable);
            }

            [Union]
            public readonly partial struct Box<T>
            {
                partial void Case(T value);
                partial void Case(int number);
                partial void Case(dynamic any);
            }

            public static class Check
            {
                public static string Run()
                {
                    var failures = new System.Collections.Generic.List<string>();
                    var number = new Sortable(5);
                    if (!number.TryGetValue(out IComparable? comparable) || !(comparable is int five) || five != 5 || number.TryGetValue(out long _))
                        failures.Add("int through IComparable");
                    if (!new Sortable("text").TryGetValue(out IComparable? text) || !Equals(text, "text") || new Sortable("text").TryGetValue(out int _))
                        failures.Add("string as IComparable");
                    if (!new Box<string>("held").TryGetValue(out object? held) || !Equals(held, "held"))
                        failures.Add("T through dynamic");
                    if (!new Box<long>(7L).TryGetValue(out long seven) || seven != 7 || new Box<long>(7L).TryGetValue(out int _))
                        failures.Add("T as long");
                    if (!new Box<long>(9).TryGetValue(out int nine) || nine != 9 || new Box<long>(9).TryGetValue(out long _))
                        failures.Add("int beside T as long");
                    if (new Box<string>((string)null!).HasValue)
                        failures.Add("null T");
                    return string.Join(", ", failures);
                }
            }
            """
        );

        await Assert.That(failures).IsEmpty();
    }
}
