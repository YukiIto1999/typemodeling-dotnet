namespace TypeModeling.Analyzers.Diagnostics.ExplicitCase;

/// <summary>pattern が後から足す case の値を受け取るかの三値</summary>
/// <remarks>値の大小と受け取る可能性の大小の一致
/// or は大きい方・and は小さい方・not は Never と Always の入れ替え</remarks>
internal enum Acceptance
{
    /// <summary>後から足す case の値の不受理</summary>
    Never,

    /// <summary>後から足す case の値を受け取るかを pattern の形から決められない度合い</summary>
    Maybe,

    /// <summary>後から足す case の値の全ての受理</summary>
    Always,
}
