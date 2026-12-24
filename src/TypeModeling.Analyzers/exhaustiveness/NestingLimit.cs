namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>網羅の判定が利用者の source の入れ子をたどる深さの上限</summary>
/// <remarks>
/// pattern と組の式と閉じた型の階層の入れ子を利用者の書く深さで再帰しても compiler より先に stack を使い切らないための上限
/// 上限を超えた switch の位置と覆う pattern を確定できない未判定
/// switch 式の網羅の警告の非抑止と閉じた型の値の switch 文の扱わない値を残す扱い
/// </remarks>
internal static class NestingLimit
{
    /// <summary>たどる入れ子の深さの上限</summary>
    /// <remarks>手で書く pattern と型の階層の深さを十分に超え一段に数個の frame を積んでも既定の stack に収まる値</remarks>
    internal const int Depth = 256;
}
