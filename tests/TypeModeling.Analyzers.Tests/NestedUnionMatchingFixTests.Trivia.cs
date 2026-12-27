using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>展開で消える構文に付いた comment の扱い</summary>
public sealed partial class NestedUnionMatchingFixTests
{
    /// <summary>層の節の全ての構文に comment を持つ switch 文</summary>
    private const string CommentedSection = """
        static int F(Party p)
            {
                switch (p.Value)
                {
                    // owners
                    case Owner o: // o
                        // inner
                        switch (o.Pet.Value) // pet
                        { // open
                            // other
                            default: // d
                                return 0; // zero
                            // cats
                            case Cat c /* c */ when c.Age > 1: // c1
                                // body
                                return 1; // one
                            // dogs
                            case Dog d:
                                return 2;
                            // end
                        } // close

                        break; // break
                    // shops
                    case Shop s:
                        return 3;
                }

                return 4;
            }
        """;

    /// <summary>comment を残した展開の結果</summary>
    private const string ExpandedSection = """
        static int F(Party p)
            {
                switch (p)
                {
                    // owners
                    // o
                    // inner
                    // pet
                    // open
                    // end
                    // close
                    // break
                    // cats
                    case Owner { Pet: Cat c } /* c */ when c.Age > 1: // c1
                        // body
                        return 1; // one
                    // dogs
                    case Owner { Pet: Dog d }:
                        return 2;
                    // other
                    case Owner: // d
                        return 0; // zero
                    // shops
                    case Shop s:
                        return 3;
                }

                return 4;
            }
        """;

    /// <summary>展開で消える switch 式の構文に付いた comment の最初の arm の前への移動</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comments_of_an_expanded_arm_are_kept()
    {
        await Verify(
            """
            static int F(Party p) => p.Value switch {
                    // owners
                    Owner /* t */ o => /* a */ o.Pet.Value switch { // inner
                        // cats
                        Cat c => 1, // one
                        // dogs
                        Dog d => 2, // two
                        // end
                    }, // after
                    Shop s => 3,
                };
            """,
            """
            static int F(Party p) => p switch {
                    // owners
                    /* t */ /* a */ // inner
                    // end
                    // after
                    // cats
                    Owner { Pet: Cat c } => 1, // one
                    // dogs
                    Owner { Pet: Dog d } => 2, // two
                    Shop s => 3,
                };
            """
        );
    }

    /// <summary>後に comment を持つ最後の arm の展開の compile と comment の保持</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comments_of_the_last_arm_are_kept()
    {
        await Verify(
            """
            static int F(Party p) => p.Value switch
                {
                    Shop s => 3,
                    Owner o => o.Pet.Value switch
                    {
                        Cat c => 1, // one
                        Dog d => 2 // two
                        // end
                    } // after
                };
            """,
            """
            static int F(Party p) => p switch
                {
                    Shop s => 3,
                    // end
                    // after
                    Owner { Pet: Cat c } => 1, // one
                    Owner { Pet: Dog d } => 2 // two
                };
            """
        );
    }

    /// <summary>展開で消える switch 文の構文に付いた comment の最初の節の前への移動
    /// 最後に移る内側の default の節の comment の節ごとの移動</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Comments_of_an_expanded_section_are_kept()
    {
        await Verify(CommentedSection, ExpandedSection);
    }
}
