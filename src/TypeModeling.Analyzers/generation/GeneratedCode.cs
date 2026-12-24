namespace TypeModeling.Analyzers.Generation;

/// <summary>生成した member に付ける生成物の印</summary>
/// <remarks>Rust の derive が生成した実装に付ける automatically_derived に当たる属性</remarks>
internal static class GeneratedCode
{
    /// <summary>生成した member に付ける GeneratedCode 属性
    /// 版は analyzer の assembly の版</summary>
    internal static readonly string Attribute =
        $"[global::System.CodeDom.Compiler.GeneratedCode(\"TypeModeling\", \"{typeof(GeneratedCode).Assembly.GetName().Version}\")]";
}
