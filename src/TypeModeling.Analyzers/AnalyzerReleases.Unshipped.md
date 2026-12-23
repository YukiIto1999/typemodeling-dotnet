; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD025 | TypeModeling | Warning | default 節が throw だけの switch 文で、閉じた型の扱わない値を残すことの警告(C# の switch 式の CS8509 に対応)
TYPMOD026 | TypeModeling | Error | C# 15 より前の版での union の値への型の pattern の禁止(C# 15 で Value に当たる意味に変わる)
TYPMOD027 | TypeModeling | Warning | C# 15 より前の版での union への Value の property pattern の警告(Roslyn 5.12 が error にする)
TYPMOD028 | TypeModeling | Warning | null を取りうる case 型を持つ union の Value の照合で、null を扱わないことの警告(C# 15 の union の照合の CS8655 に対応)
TYPMOD029 | TypeModeling | Error | Never と値を持たない struct の値を null、default、cast、引数なしの構築で作ることの禁止
TYPMOD030 | TypeModeling | Warning | 閉じた型と union の case 型の書き込める field、property、indexer の警告(F# の record と union の case の不変に対応)
TYPMOD031 | TypeModeling | Warning | 閉じた型と union の case の record が参照で比べる member を持つことの警告(F# の record と union の構造の等価に対応)
TYPMOD032 | TypeModeling | Error | struct の値オブジェクトの、Parse を経ない default と引数なしの構築の禁止
TYPMOD040 | TypeModeling | Error | 閉じた階層のどの型も実装しない interface への明示の変換の禁止(C# 15 の閉じた class の仕様の CS0030 に対応)
TYPMOD050 | TypeModeling | Error | 比較できない型引数を持つ Result と Option の順序の比較の禁止(F# の comparison の制約と Rust の Ord の境界に対応)
TYPMOD055 | TypeModeling | Error | [Comparable] の型の、順序を持たない member と宣言の順を持たない case の禁止
TYPMOD056 | TypeModeling | Error | 数でない基底値を持つ型と、[ValueObject] の無い型への [Quantity] の禁止(F# の単位が数の型にだけ付くことに対応)
TYPMOD057 | TypeModeling | Warning | [Equatable] の型が参照で比べる member を持つことの警告
TYPMOD059 | TypeModeling | Error | 閉じた型の中の、generator が sealed と基底型を補えない入れ子の partial の宣言の禁止(F# の union の型の中に並べる case に対応)
TYPMOD301 | TypeModeling | Info | C# 15 の union 宣言に書き換えられる [Union] の Case の宣言(code fix が union 宣言に書き換える)
TYPMOD302 | TypeModeling | Info | C# 15 の union の照合に書き換えられる union の Value への照合(code fix が .Value を外す)
TYPMOD303 | TypeModeling | Info | C# 15 の closed に書き換えられる [Closed] abstract の宣言(code fix が [Closed] と abstract を外して closed を付ける)
TYPMOD304 | TypeModeling | Warning | 廃止を予告中の partial コンストラクタの union 宣言の形(code fix が partial void Case の宣言に書き換える)
TYPMOD305 | TypeModeling | Warning | 廃止を予告中の [ValueObject<T>] の record の値オブジェクトの形(code fix が [ValueObject] の sealed partial class に書き換える)
TYPMOD306 | TypeModeling | Info | C# 15 の一つの入れ子の pattern に書き換えられる、層になった union の Value への照合(code fix が層を展開する)
TYPMOD307 | TypeModeling | Info | C# 15 の union 変換に書き換えられる interface の case からの new による構築(code fix が new を外す)
TYPMOD325 | TypeModeling | Info | C# 9 の record に書き換えられる [Equatable] の class(code fix が位置引数の sealed record に書き換え、生成した With の呼び出しを with 式にする)
