using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>行頭か行をまたぐ位置の comment と comma と字下げの扱い</summary>
public sealed partial class NestedUnionMatchingFixTests
{
    /// <summary>case の後の comment の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comment_after_a_case_keyword_is_kept()
    {
        await Verify(
            "static int F(Party p) { switch (p) { case Owner o: switch (o.Pet) { case /* c */ Cat: return 1; } break; case Shop: return 8; } return 0; }",
            "static int F(Party p) { switch (p) { case /* c */ Owner { Pet: Cat }: return 1; case Shop: return 8; } return 0; }"
        );
    }

    /// <summary>内側の括弧と同じ位置から始まる行頭の comment の一度だけの保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comments_at_the_start_of_a_line_are_kept_once()
    {
        await Verify(
            """
            static int F(Party p) => p switch
                {
                    Owner o => o.Pet switch
                    {
            /* first */
                        Cat => 1,
                        Dog => 2,
            /* end */
                    },
                    Shop => 3,
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    /* end */ /* first */ Owner { Pet: Cat } => 1,
                    Owner { Pet: Dog } => 2,
                    Shop => 3,
                };
            """
        );
    }

    /// <summary>comma の無い外側の最後の arm の後の comment の一度だけの保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comment_after_a_last_arm_without_a_comma_is_kept_once()
    {
        await Verify(
            """
            static int F(Party p) => p switch
                {
                    Shop => 3,
                    Owner o => o.Pet switch
                    {
                        Cat => 1,
                        Dog => 2,
                    } // after
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    Shop => 3,
                    // after
                    Owner { Pet: Cat } => 1,
                    Owner { Pet: Dog } => 2,
                };
            """
        );
    }

    /// <summary>次の行の先頭の comma の arm の直後への移動</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comma_on_the_next_line_follows_the_arm()
    {
        await Verify(
            """
            static int F(Party p) => p switch
                {
                    Owner o => o.Pet switch
                    {
                        Cat => 1,
                        Dog => 2
                    }
                    ,
                    Shop => 3
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    Owner { Pet: Cat } => 1,
                    Owner { Pet: Dog } => 2,
                    Shop => 3
                };
            """
        );
    }

    /// <summary>一行の内側の switch 式の後の外側の改行の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Line_break_after_a_layer_on_one_line_is_kept()
    {
        await Verify(
            """
            static int F(Party p) => p switch
                {
                    Owner o => o.Pet switch { Cat => 1, Dog => 2 }, // pets
                    Shop => 3,
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    Owner { Pet: Cat } => 1, Owner { Pet: Dog } => 2, // pets
                    Shop => 3,
                };
            """
        );
    }

    /// <summary>外側の arm より浅い内側の arm の字下げの保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Inner_arms_left_of_the_outer_arm_keep_their_lines()
    {
        await Verify(
            """
            static int F(Party p) => p switch
                {
                    Owner o => o.Pet switch
                    {
                  Cat => 1,
                  Dog => 2,
                    },
                    Shop => 3,
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    Owner { Pet: Cat } => 1,
                  Owner { Pet: Dog } => 2,
                    Shop => 3,
                };
            """
        );
    }
}
