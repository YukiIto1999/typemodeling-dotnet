namespace TypeModeling.Analyzers.Tests;

/// <summary>FixAll に渡す文書の組</summary>
public sealed partial class AddSequenceEqualityFixTests
{
    /// <summary>一つの宣言の二つの record の member ごとの診断</summary>
    private static readonly string[] RecordsInOneDocument =
    [
        """
        using TypeModeling.Domain;

        [Closed]
        public abstract record Shape;

        public sealed record Polygon(int[] Points, byte[] Colors) : Shape;

        public sealed record Route(long[] Steps, char[] Marks) : Shape { }
        """,
    ];

    /// <summary>一つの文書の二つの partial の宣言にそれぞれ列を持つ [Equatable] の class</summary>
    private static readonly string[] PartialsInOneDocument =
    [
        """
        using TypeModeling.Domain;

        [Equatable]
        public partial class Pair
        {
            public int[] Left { get; } = new int[0];
        }

        public partial class Pair
        {
            public int[] Right { get; } = new int[0];
        }
        """,
    ];

    /// <summary>二つの文書の partial の宣言にそれぞれ列を持つ [Equatable] の class と一つの宣言の class</summary>
    private static readonly string[] PartialsInTwoDocuments =
    [
        """
        using TypeModeling.Domain;

        [Equatable]
        public partial class Pair
        {
            public int[] Left { get; } = new int[0];

            public string[] Labels { get; } = new string[0];
        }
        """,
        """
        using TypeModeling.Domain;

        public partial class Pair
        {
            public int[] Right { get; } = new int[0];
        }

        [Equatable]
        public partial class Single
        {
            public byte[] Bytes { get; } = new byte[0];
        }
        """,
    ];
}
