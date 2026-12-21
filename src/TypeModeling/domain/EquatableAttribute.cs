namespace TypeModeling.Domain;

/// <summary>class の member の宣言の順の構造の等価と、member ごとの With の method の生成を求める標識</summary>
/// <remarks>record の無い C# 7.3 から 8 で、sealed partial class を record と同じ構造の等価にする</remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class EquatableAttribute : Attribute;
