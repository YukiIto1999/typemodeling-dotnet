using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>移行の全ての診断を一つの dotnet format のコマンドに並べたときの書き換え</summary>
public sealed partial class MigrationCommandTests
{
    private const string Domain = """
        using System.Runtime.CompilerServices;
        using TypeModeling.Domain;

        namespace Probe;

        [Equatable]
        public sealed partial class Cat
        {
            public Cat(string name) { Name = name; }
            public string Name { get; }
        }

        public sealed record Dog;
        public interface INotice;

        [Closed]
        public abstract record Shape;
        public sealed record Circle : Shape;

        [Union]
        public partial struct Pet
        {
            partial void Case(Cat value);
            partial void Case(Dog value);

            public string Name() => Value switch { Cat cat => cat.Name, Dog => "dog" };
        }

        public sealed record Adopted(Pet Pet);
        public sealed record Failure;

        [Union]
        public partial struct Outcome
        {
            partial void Case(Adopted value);
            partial void Case(Failure value);
        }

        [Union]
        public partial struct Notification
        {
            partial void Case(INotice value);
            partial void Case(Dog value);
        }

        [Union]
        public partial struct Quantity
        {
            partial void Case(int value);
            partial void Case(string value);

            public bool Same(Key other) => TryGetValue(out int mine) && other.TryGetValue(out int theirs) && mine == theirs;
        }

        [Union]
        public partial struct Key
        {
            partial void Case(int value);
            partial void Case(Dog value);

            public bool Same(Quantity other) => TryGetValue(out int mine) && other.TryGetValue(out int theirs) && mine == theirs;
        }
        """;

    private const string Use = """
        namespace Probe;

        public static class Use
        {
            public static string Describe(Outcome outcome) => outcome.Value switch
            {
                Adopted adopted => adopted.Pet.Value switch
                {
                    Cat cat => cat.Name,
                    Dog => "dog",
                },
                Failure => "failure",
            };

            public static Notification Wrap(INotice notice) => new Notification(notice);

            public static bool Filled(Quantity quantity, Key key) => quantity.HasValue && key.HasValue;
        }
        """;

    private const string MigratedDomain = """
        using System.Runtime.CompilerServices;
        using TypeModeling.Domain;

        namespace Probe;

        public sealed record Cat(string Name);

        public sealed record Dog;
        public interface INotice;

        public closed record Shape;
        public sealed record Circle : Shape;

        public union Pet(Cat, Dog)
        {
            public string Name() => this switch { Cat cat => cat.Name, Dog => "dog" };
        }

        public sealed record Adopted(Pet Pet);
        public sealed record Failure;

        public union Outcome(Adopted, Failure);

        public union Notification(INotice, Dog);

        public union Quantity(int, string)
        {
            public bool Same(Key other) => this is int mine && other is int theirs && mine == theirs;
        }

        public union Key(int, Dog)
        {
            public bool Same(Quantity other) => this is int mine && other is int theirs && mine == theirs;
        }
        """;

    private const string MigratedUse = """
        namespace Probe;

        public static class Use
        {
            public static string Describe(Outcome outcome) => outcome switch
            {
                Adopted(Cat cat) => cat.Name,
                Adopted(Dog) => "dog",
                Failure => "failure",
            };

            public static Notification Wrap(INotice notice) => notice;

            public static bool Filled(Quantity quantity, Key key) => quantity is not null && key is not null;
        }
        """;

    /// <summary>診断をどの順で直しても手直しの要らない同じ C# 15 のコードになること</summary>
    /// <param name="order">直す診断の ID の順</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("TYPMOD301 TYPMOD302 TYPMOD303 TYPMOD306 TYPMOD307 TYPMOD308 TYPMOD325")]
    [Arguments("TYPMOD325 TYPMOD308 TYPMOD307 TYPMOD306 TYPMOD303 TYPMOD302 TYPMOD301")]
    [Arguments("TYPMOD306 TYPMOD302 TYPMOD325 TYPMOD301 TYPMOD308 TYPMOD303 TYPMOD307")]
    public async Task One_command_with_every_migration_reaches_the_same_code_in_any_order(
        string order
    )
    {
        var ids = order.Split(' ');
        var migrated = await RunAsync([Domain, Use], ids, LanguageVersion.Preview);

        await Assert.That(migrated.Problems).IsEmpty();
        await Assert.That(migrated.Remaining).IsEmpty();
        await Assert.That(migrated.Sources[0]).IsEqualTo(MigratedDomain);
        await Assert.That(migrated.Sources[1]).IsEqualTo(MigratedUse);
    }
}
