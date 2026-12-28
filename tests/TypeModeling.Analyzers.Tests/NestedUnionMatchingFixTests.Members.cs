using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>内側の arm の値と外側の変数と手書きの Deconstruct で変わる pattern の形</summary>
public sealed partial class NestedUnionMatchingFixTests
{
    /// <summary>内側の arm ごとに外側の型へ変換される層の書き換え</summary>
    /// <param name="before">移行前の member</param>
    /// <param name="after">移行後の member</param>
    /// <returns>照合の完了</returns>
    /// <remarks>
    /// 内側の自然な型と外側の型の一致
    /// 自然な型の無い内側の対象の型への変換
    /// </remarks>
    [Test]
    [Arguments(
        "static long F(Party p) => p switch { Owner o => o.Pet switch { Cat => 1, Dog => 2L }, Shop => 3L };",
        "static long F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: Dog } => 2L, Shop => 3L };"
    )]
    [Arguments(
        "static object F(Party p) => p switch { Owner o => o.Pet switch { Cat => 1, Dog => \"x\" }, Shop => 3L };",
        "static object F(Party p) => p switch { Owner { Pet: Cat } => 1, Owner { Pet: Dog } => \"x\", Shop => 3L };"
    )]
    public async Task Layer_whose_arms_convert_one_by_one_becomes_nested_patterns(
        string before,
        string after
    )
    {
        await Verify(before, after);
    }

    /// <summary>外側の変数を使う arm と節だけでの変数の保持</summary>
    /// <param name="before">移行前の member</param>
    /// <param name="after">移行後の member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "static int F(Party p) => p switch { Owner o => o.Pet switch { Cat when o.Name == \"a\" => 1, Cat => o.Name.Length, Dog => 2 }, Shop => 3 };",
        "static int F(Party p) => p switch { Owner { Pet: Cat } o when o.Name == \"a\" => 1, Owner { Pet: Cat } o => o.Name.Length, Owner { Pet: Dog } => 2, Shop => 3 };"
    )]
    [Arguments(
        "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat: return 1; default: return o.Name.Length; } case Shop: return 8; } return 0; }",
        "static int F(Party p) { switch (p) { case Owner { Pet: Cat }: return 1; case Owner o: return o.Name.Length; case Shop: return 8; } return 0; }"
    )]
    public async Task Outer_variable_stays_where_it_is_used(string before, string after)
    {
        await Verify(before, after);
    }

    /// <summary>case のラベルを併せ持つ内側の default の節の最後への移動</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Default_that_shares_its_section_moves_last()
    {
        await Verify(
            "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case Cat: default: return 1; case Dog: return 2; } case Shop: return 8; } return 0; }",
            "static int F(Party p) { switch (p) { case Owner { Pet: Dog }: return 2; case Owner { Pet: Cat }: case Owner: return 1; case Shop: return 8; } return 0; }"
        );
    }

    /// <summary>本体を読めない参照先の Deconstruct での property の pattern</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Deconstruct_of_a_referenced_assembly_is_not_used()
    {
        var library = FixCompilation.Metadata(
            UnionMatchingSource.Preview,
            """
            namespace Depot;

            public sealed class Bolt { }
            public sealed class Nut { }
            public union Part(Bolt, Nut);
            public sealed class Tray
            {
                public Part Part => new Bolt();
                public void Deconstruct(out Part part) => part = new Nut();
            }
            """
        );
        await Verify(
            """
            public union Slot(Depot.Tray, Shop);
                static int F(Slot s) => s switch { Depot.Tray t => t.Part switch { Depot.Bolt => 1, Depot.Nut => 2 }, Shop => 3 };
            """,
            """
            public union Slot(Depot.Tray, Shop);
                static int F(Slot s) => s switch { Depot.Tray { Part: Depot.Bolt } => 1, Depot.Tray { Part: Depot.Nut } => 2, Shop => 3 };
            """,
            UnionMatchingSource.Preview with
            {
                References = UnionMatchingSource.Preview.References.Add(library),
            }
        );
    }

    /// <summary>member を返すだけの手書きの Deconstruct での位置の pattern
    /// 他の Deconstruct での property の pattern</summary>
    /// <param name="deconstruct">case 型の Deconstruct</param>
    /// <param name="pattern">内側の pattern を ~ とした展開後の pattern</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments("public void Deconstruct(out Pet pet) => pet = Pet;", "Cell(~)")]
    [Arguments("public void Deconstruct(out Pet pet) => pet = this.Pet;", "Cell(~)")]
    [Arguments("public void Deconstruct(out Pet pet) { pet = Pet; }", "Cell(~)")]
    [Arguments("public void Deconstruct(out Pet Pet) => Pet = this.Pet;", "Cell(~)")]
    [Arguments("public void Deconstruct(out Pet pet) => pet = Other;", "Cell { Pet: ~ }")]
    [Arguments("public void Deconstruct(out Pet pet) => pet = this.Other;", "Cell { Pet: ~ }")]
    [Arguments("public void Deconstruct(out Pet pet) => pet = First.Pet;", "Cell { Pet: ~ }")]
    [Arguments("public void Deconstruct(out Pet pet) => pet = new Dog();", "Cell { Pet: ~ }")]
    [Arguments("public void Deconstruct(out Pet pet) => Other = pet = Pet;", "Cell { Pet: ~ }")]
    [Arguments(
        "public void Deconstruct(out Pet pet) { pet = Pet; pet = Other; }",
        "Cell { Pet: ~ }"
    )]
    public async Task Written_deconstruct_is_used_only_when_it_returns_the_member(
        string deconstruct,
        string pattern
    )
    {
        var cell = $$"""
            public sealed class Cell
                {
                    public static readonly Cell First = new();
                    public Pet Pet => new Cat();
                    public Pet Other { get; set; } = new Dog();
                    {{deconstruct}}
                }
                public union Slot(Cell, Shop);
            """;
        var cat = pattern.Replace("~", "Cat", StringComparison.Ordinal);
        var dog = pattern.Replace("~", "Dog", StringComparison.Ordinal);
        await Verify(
            $"{cell}\n    static int F(Slot s) => s switch {{ Cell c => c.Pet switch {{ Cat => 1, Dog => 2 }}, Shop => 3 }};",
            $"{cell}\n    static int F(Slot s) => s switch {{ {cat} => 1, {dog} => 2, Shop => 3 }};"
        );
    }
}
