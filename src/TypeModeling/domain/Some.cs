namespace TypeModeling.Domain;

/// <summary>Option の値を持つ case</summary>
/// <remarks>値の型だけを持つので、どの Option へもそのまま変換できる</remarks>
/// <typeparam name="T">値の型</typeparam>
/// <param name="Value">持つ値</param>
public readonly record struct Some<T>(T Value);
