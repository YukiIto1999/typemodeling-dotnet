namespace TypeModeling.Domain;

/// <summary>Option の値を持たない case</summary>
/// <remarks>型引数を持たないので、どの Option へもそのまま変換できる</remarks>
public readonly record struct None
{
    /// <summary>case の名前だけの文字列表現</summary>
    /// <returns>"None"</returns>
    public override string ToString() => nameof(None);
}
