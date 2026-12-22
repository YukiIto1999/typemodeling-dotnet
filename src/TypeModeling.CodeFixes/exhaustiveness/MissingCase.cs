namespace TypeModeling.CodeFixes.Exhaustiveness;

/// <summary>switch 文に足す一つの葉</summary>
/// <param name="Name">global:: から修飾した型の名前か、enum の member の参照</param>
/// <param name="IsConstant">enum の member の定数なら true</param>
internal sealed record MissingCase(string Name, bool IsConstant)
{
    /// <summary>試験の switch 式の arm の pattern</summary>
    internal string Pattern => IsConstant ? Name : Name + " _";
}
