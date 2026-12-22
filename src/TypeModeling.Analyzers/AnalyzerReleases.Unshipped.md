; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD025 | TypeModeling | Warning | default 節が throw だけの switch 文で、閉じた型の扱わない値を残すことの警告(C# の switch 式の CS8509 に対応)
