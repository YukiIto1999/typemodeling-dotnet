namespace TypeModeling.Analyzers.Exhaustiveness;

/// <summary>外の非網羅の型を開いた試験の計画</summary>
/// <param name="Fillers">足す pattern と書き換える部分 pattern</param>
/// <param name="Types">開いた型の名前を並べた文字列</param>
internal sealed record OpenedPlan(FillerPlan Fillers, string Types);
