namespace TypeModeling.Domain;

/// <summary>型引数を推論させる Option の case の構築</summary>
public static class Option
{
    /// <summary>値を持たない case</summary>
    /// <remarks>どの値の型の Option にも変換できる</remarks>
    public static None None => default;

    /// <summary>値を持つ case の構築</summary>
    /// <typeparam name="T">値の型</typeparam>
    /// <param name="value">持つ値</param>
    /// <returns>どの Option にも変換できる値を持つ case</returns>
    public static Some<T> Some<T>(T value) => new(value);
}
