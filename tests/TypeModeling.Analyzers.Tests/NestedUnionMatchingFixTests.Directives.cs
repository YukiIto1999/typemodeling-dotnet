using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace TypeModeling.Analyzers.Tests;

/// <summary>層の中の前処理の指示の扱い</summary>
public sealed partial class NestedUnionMatchingFixTests
{
    /// <summary>前処理の指示を層の中に持つ照合への報告の無さ
    /// 指示が層の前にある照合の書き換え</summary>
    /// <returns>照合の完了</returns>
    [Test]
    public async Task Directive_inside_the_layer_blocks_the_expansion()
    {
        await Assert
            .That(
                await ReportedIn(
                    """
                    static int F(Party p) => p.Value switch
                        {
                            Owner o => o.Pet.Value switch
                            {
                    #if X
                                Cat c => 1,
                    #else
                                Cat c => 5,
                    #endif
                                Dog d => 2,
                            },
                            Shop s => 3,
                        };
                    """
                )
            )
            .IsEmpty();
        await Verify(
            """
            static int F(Party p) => p.Value switch
                {
            #if X
                    Shop s => 3,
            #else
                    Shop s => 4,
            #endif
                    Owner o => o.Pet.Value switch
                    {
                        Cat c => 1,
                        Dog d => 2,
                    },
                };
            """,
            """
            static int F(Party p) => p switch
                {
            #if X
                    Shop s => 3,
            #else
                    Shop s => 4,
            #endif
                    Owner { Pet: Cat c } => 1,
                    Owner { Pet: Dog d } => 2,
                };
            """
        );
    }
}
