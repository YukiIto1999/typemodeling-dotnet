namespace TypeModeling.Domain;

/// <summary>C# の closed 修飾子に対応する閉じた型の標識</summary>
/// <remarks>
/// abstract class での直接の派生の同じ assembly への閉じ
/// enum での値の名前付きの member への閉じ
/// </remarks>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Enum,
    Inherited = false,
    AllowMultiple = false
)]
public sealed class ClosedAttribute : Attribute;
