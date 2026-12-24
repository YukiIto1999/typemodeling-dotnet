namespace TypeModeling.Domain;

/// <summary>Option の値を持つ case</summary>
/// <remarks>同じ値の型の Option への暗黙の変換</remarks>
/// <typeparam name="T">値の型</typeparam>
/// <param name="Value">持つ値</param>
public readonly record struct Some<T>(T Value);
