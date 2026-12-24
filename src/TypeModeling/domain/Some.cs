namespace TypeModeling.Domain;

/// <summary>Option の値を持つ case</summary>
/// <remarks>
/// どの Option へもそのままの変換
/// 理由: 値の型だけを持つ型
/// </remarks>
/// <typeparam name="T">値の型</typeparam>
/// <param name="Value">持つ値</param>
public readonly record struct Some<T>(T Value);
