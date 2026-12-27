using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>層の重なりと null のラベルと空白を挟まない comment</summary>
public sealed partial class NestedUnionMatchingFixTests
{
    /// <summary>三段の層の一度の展開</summary>
    /// <param name="before">移行前の member</param>
    /// <param name="after">移行後の member</param>
    /// <returns>照合の完了</returns>
    [Test]
    [Arguments(
        "static int F(Estate e) => e switch { Held h => h.Party switch { Owner o => o.Pet switch { Cat => 1, Dog => 2 }, Shop => 3 }, Site => 4 };",
        "static int F(Estate e) => e switch { Held(Owner { Pet: Cat }) => 1, Held(Owner { Pet: Dog }) => 2, Held(Shop) => 3, Site => 4 };"
    )]
    [Arguments(
        "static int F(Estate e) => e.Value switch { Site => 4, Held h => h.Party.Value switch { Shop => 3, Owner o => o.Pet.Value switch { Cat => 1, _ => 2 }, _ => 5 }, _ => 6 };",
        "static int F(Estate e) => e switch { Site => 4, Held(Shop) => 3, Held(Owner { Pet: Cat }) => 1, Held(Owner { Pet: _ }) => 2, Held(_) => 5, _ => 6 };"
    )]
    public async Task Three_layers_become_one_pattern(string before, string after)
    {
        await Verify(before, after);
    }

    /// <summary>union への照合の null のラベルの保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Null_label_on_a_union_stays_a_constant()
    {
        await Verify(
            "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case null: return 1; case Cat: return 2; } break; case null: return 8; } return 0; }",
            "static int F(Party p) { switch (p) { case Owner { Pet: null }: return 1; case Owner { Pet: Cat }: return 2; case null: return 8; } return 0; }"
        );
    }

    /// <summary>構文との間に空白の無い comment の一度だけの保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comments_without_a_space_around_them_are_kept_once()
    {
        await Verify(
            """
            static int F(Party p) => p switch
                {
                    Owner o => o.Pet switch
                    {
                        /* cat */Cat => 1,
                        Dog => 2/* dog */,
                    /* end */}/* owner */,
                    Shop => 3,
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    /* end */ /* cat */ Owner { Pet: Cat } => 1,
                    Owner { Pet: Dog } => 2/* dog *//* owner */,
                    Shop => 3,
                };
            """
        );
    }
}
