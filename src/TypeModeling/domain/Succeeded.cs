namespace TypeModeling.Domain;

/// <summary>Result の成功の case</summary>
/// <remarks>
/// 失敗の型が違う Result へもそのままの変換
/// 理由: 成功の型だけを持つ型
/// </remarks>
/// <typeparam name="TValue">成功の値の型</typeparam>
/// <param name="Value">成功の値</param>
public readonly record struct Succeeded<TValue>(TValue Value);
