using TypeModeling.Domain;

namespace TypeModeling.Specification;

/// <summary>利用者の project が選べる C# の版
/// 値: Roslyn の LanguageVersion の値と同じ</summary>
public enum LanguageVersion
{
    /// <summary>C# 7.3
    /// netstandard2.0 と .NET Framework の既定</summary>
    CSharp73 = 703,

    /// <summary>C# 8</summary>
    CSharp8 = 800,

    /// <summary>C# 9</summary>
    CSharp9 = 900,

    /// <summary>C# 10</summary>
    CSharp10 = 1000,

    /// <summary>C# 11</summary>
    CSharp11 = 1100,

    /// <summary>C# 12</summary>
    CSharp12 = 1200,

    /// <summary>C# 13</summary>
    CSharp13 = 1300,

    /// <summary>C# 14</summary>
    CSharp14 = 1400,

    /// <summary>C# 15</summary>
    CSharp15 = 1500,

    /// <summary>C# 16
    /// 提案の段階で対応の範囲に入らない移行先の予定だけの版</summary>
    CSharp16 = 1600,
}

/// <summary>利用者の project が解決する TypeModeling の実行時のライブラリの target framework</summary>
[Closed]
public enum Runtime
{
    /// <summary>netstandard2.0
    /// .NET Framework と net10.0 より前の .NET が解決する実行時</summary>
    NetStandard20,

    /// <summary>net10.0</summary>
    Net10,

    /// <summary>net11.0
    /// BCL が union の型を持つ実行時</summary>
    Net11,
}

/// <summary>利用者の build が使う C# のコンパイラ
/// analyzer と generator が動く全ての版</summary>
[Closed]
public enum Compiler
{
    /// <summary>Roslyn 4.14(.NET SDK 9.0.300)
    /// 対応の下限</summary>
    Roslyn414,

    /// <summary>Roslyn 5.0(.NET SDK 10.0.100)</summary>
    Roslyn50,

    /// <summary>Roslyn 5.12(.NET SDK 11.0.100)</summary>
    Roslyn512,
}

/// <summary>対応の範囲
/// 能力の帯が隙間も重なりもなく覆うこの範囲の全ての組</summary>
public static class SupportRange
{
    /// <summary>対応する言語の版の昇順の列</summary>
    public static IReadOnlyList<LanguageVersion> LanguageVersions { get; } =
    [
        LanguageVersion.CSharp73,
        LanguageVersion.CSharp8,
        LanguageVersion.CSharp9,
        LanguageVersion.CSharp10,
        LanguageVersion.CSharp11,
        LanguageVersion.CSharp12,
        LanguageVersion.CSharp13,
        LanguageVersion.CSharp14,
        LanguageVersion.CSharp15,
    ];

    /// <summary>対応する実行時のライブラリの target framework</summary>
    public static IReadOnlyList<Runtime> Runtimes { get; } =
    [Runtime.NetStandard20, Runtime.Net10, Runtime.Net11];

    /// <summary>対応するコンパイラ</summary>
    public static IReadOnlyList<Compiler> Compilers { get; } =
    [Compiler.Roslyn414, Compiler.Roslyn50, Compiler.Roslyn512];

    /// <summary>コンパイラが受け付ける最も新しい言語の版(preview は対象外)</summary>
    /// <param name="compiler">コンパイラ</param>
    /// <returns>言語の版</returns>
    public static LanguageVersion MaximumLanguageVersion(Compiler compiler) =>
        compiler switch
        {
            Compiler.Roslyn414 => LanguageVersion.CSharp13,
            Compiler.Roslyn50 => LanguageVersion.CSharp14,
            Compiler.Roslyn512 => LanguageVersion.CSharp15,
        };
}
