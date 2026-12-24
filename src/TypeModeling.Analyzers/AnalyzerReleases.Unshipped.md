; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
TYPMOD308 | TypeModeling | Info | 値型の case を box する C# 15 の union 宣言に書き換えられる [Union] の宣言(code fix が書き換える)
